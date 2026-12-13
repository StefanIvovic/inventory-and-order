import { Component, inject, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Observable, catchError, of } from 'rxjs';
import { ConfirmData, ConfirmDialog } from '../confirm-dialog';
import { DataActions, DataColumn, DataFilters } from '../data-table/column';
import { DataSource } from '../data-table/data-source';
import { DataTable } from '../data-table/data-table';
import { PageHeader } from '../layout/page-header';
import { LookupSelect, LookupSelectValue } from '../lookups/lookup-select';
import { LookupsApi } from '../lookups/lookups-api';
import { messageOf } from '../problems';
import { SessionService } from '../session/session.service';
import { WarehouseDialog, WarehouseDialogData } from './warehouse-dialog';
import { WarehouseItem, WarehouseList, WarehousesApi, inventoryService } from './warehouses-api';

interface StatusFilter {
  status: string | null;
}

const statusList = 'warehouse-status';
const allStatuses = 'all';
const noFilters: StatusFilter = { status: 'active' };
const changeFailed = 'The warehouse could not be changed. Please try again.';
const snackDuration = 5000;

@Component({
  selector: 'app-warehouses-page',
  imports: [MatButtonModule, MatIconModule, PageHeader, LookupSelect, DataTable, DataColumn, DataActions, DataFilters],
  template: `
    @if (!available) {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Warehouses">
        @if (canCreate()) {
          <button matButton="filled" type="button" (click)="create()"><mat-icon>add</mat-icon>Create warehouse</button>
        }
      </app-page-header>
      <app-data-table
        [source]="source"
        noun="warehouses"
        searchLabel="Search code or name"
        searchButtonLabel="Search warehouses"
        wideSearch
        [searchMaxLength]="200"
        noneText="No warehouses yet."
        [(filters)]="filters"
        [defaults]="noFilters"
      >
        <ng-container appFilters>
          <app-lookup-select
            data-filter="status"
            typeCode="warehouse-status"
            label="Status"
            emptyLabel="All"
            [service]="service"
            [value]="filters().status"
            (valueChange)="filterStatus($event)"
          />
        </ng-container>
        <ng-template appColumn="code" header="Code" let-warehouse>{{ warehouse.code }}</ng-template>
        <ng-template appColumn="name" header="Name" let-warehouse><span class="text" [title]="warehouse.name">{{ warehouse.name }}</span></ng-template>
        <ng-template appColumn="address" header="Address" let-warehouse><span class="text" [title]="warehouse.address">{{ warehouse.address }}</span></ng-template>
        <ng-template appColumn="status" header="Status" let-warehouse>{{ statusName(warehouse) }}</ng-template>
        <ng-template appActions let-warehouse>
          @if (warehouse.actions.canEdit) {
            <button matButton type="button" (click)="edit(warehouse)"><mat-icon>edit</mat-icon>Edit</button>
          }
          @if (warehouse.actions.canDeactivate) {
            <button matButton class="danger" type="button" (click)="deactivate(warehouse)"><mat-icon>block</mat-icon>Deactivate</button>
          }
        </ng-template>
      </app-data-table>
    }
  `,
  styles: `
    .text {
      display: block;
      max-width: 24rem;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
  `,
})
export class WarehousesPage {
  private readonly api = inject(WarehousesApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly table = viewChild<DataTable<StatusFilter, WarehouseItem, WarehouseList>>(DataTable);
  private readonly session = inject(SessionService).state();

  protected readonly available = this.session.kind === 'signed-in' && this.session.user.userType !== 'platform';
  protected readonly service = inventoryService;
  protected readonly noFilters = noFilters;
  protected readonly filters = signal(noFilters);
  protected readonly statuses = toSignal(
    this.available ? inject(LookupsApi).values(statusList, { background: true }, inventoryService).pipe(catchError(() => of([]))) : of([]),
    { initialValue: [] },
  );
  protected readonly source: DataSource<StatusFilter, WarehouseItem, WarehouseList> = {
    load: (request, options) => this.api.list({ ...request, filters: { status: request.filters.status ?? allStatuses } }, options),
  };

  protected canCreate(): boolean {
    const table = this.table();
    return (table?.state() === 'loaded' || table?.state() === 'empty') && table.current()?.actions.canCreate === true;
  }

  protected statusName(warehouse: WarehouseItem): string {
    return this.statuses().find((status) => status.code === warehouse.status)?.name ?? '';
  }

  protected filterStatus(value: LookupSelectValue): void {
    this.filters.set({ status: typeof value === 'string' ? value : null });
  }

  protected create(): void {
    this.openDialog({ id: null });
  }

  protected edit(warehouse: WarehouseItem): void {
    this.openDialog({ id: warehouse.id });
  }

  protected deactivate(warehouse: WarehouseItem): void {
    this.dialog
      .open<ConfirmDialog, ConfirmData, boolean>(ConfirmDialog, {
        data: {
          title: 'Deactivate warehouse',
          text: `Deactivate ${warehouse.code}? Stock can no longer be received into it or adjusted there. A warehouse that holds stock cannot be deactivated.`,
          destructive: true,
          confirm: 'Deactivate',
        },
      })
      .afterClosed()
      .subscribe((confirmed) => {
        if (confirmed) {
          this.change(this.api.deactivate(warehouse.id), `Warehouse ${warehouse.code} deactivated.`);
        }
      });
  }

  private openDialog(data: WarehouseDialogData): void {
    this.dialog
      .open<WarehouseDialog, WarehouseDialogData, string>(WarehouseDialog, { data })
      .afterClosed()
      .subscribe((code) => {
        if (code) {
          this.snackBar.open(`Warehouse ${code} saved.`, undefined, { duration: snackDuration });
          this.table()?.restart();
        }
      });
  }

  private change(action: Observable<void>, done: string): void {
    action.subscribe({
      next: () => {
        this.snackBar.open(done, undefined, { duration: snackDuration });
        this.table()?.restart();
      },
      error: (error: unknown) => {
        this.snackBar.open(messageOf(error, changeFailed), undefined, { duration: snackDuration });
        this.table()?.restart();
      },
    });
  }
}
