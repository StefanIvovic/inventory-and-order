import { Component, inject, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { catchError, of } from 'rxjs';
import { DataActions, DataColumn, DataFilters } from '../data-table/column';
import { DataSource } from '../data-table/data-source';
import { DataTable } from '../data-table/data-table';
import { PageHeader } from '../layout/page-header';
import { SessionService } from '../session/session.service';
import { WarehouseItem, WarehousesApi } from '../warehouses/warehouses-api';
import { AdjustDialog, AdjustDialogData, AdjustResult } from './adjust-dialog';
import { ReceiveDialog, ReceiveResult } from './receive-dialog';
import { StockApi, StockFilters, StockItem, StockList } from './stock-api';
import { StockHistory, StockHistoryData } from './stock-history';

const snackDuration = 5000;
const allWarehouses = 'all';
const noFilters: StockFilters = { warehouseId: allWarehouses };

@Component({
  selector: 'app-stock-page',
  imports: [MatButtonModule, MatIconModule, MatFormFieldModule, MatSelectModule, PageHeader, DataTable, DataColumn, DataActions, DataFilters],
  template: `
    @if (!available) {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Stock">
        @if (canReceive()) {
          <button matButton="filled" type="button" (click)="receive()"><mat-icon>move_to_inbox</mat-icon>Receive stock</button>
        }
      </app-page-header>
      <app-data-table
        [source]="source"
        noun="stock"
        searchLabel="Search SKU or product name"
        searchButtonLabel="Search stock"
        wideSearch
        [searchMaxLength]="200"
        emptyText="No stock matches these filters."
        noneText="No stock yet."
        rangeNoun="rows"
        [(filters)]="filters"
        [defaults]="noFilters"
      >
        <ng-container appFilters>
          <mat-form-field class="warehouse">
            <mat-label>Warehouse</mat-label>
            <mat-select data-filter="warehouse" [value]="filters().warehouseId" (selectionChange)="filters.set({ warehouseId: $event.value })">
              <mat-option [value]="allWarehouses">All warehouses</mat-option>
              @for (option of warehouses(); track option.id) {
                <mat-option [value]="option.id">{{ option.code }} · {{ option.name }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        </ng-container>
        <ng-template appColumn="sku" header="SKU" let-line>{{ line.sku }}</ng-template>
        <ng-template appColumn="product" header="Product" let-line><span class="text" [title]="line.productName">{{ line.productName }}</span></ng-template>
        <ng-template appColumn="warehouse" header="Warehouse" let-line>{{ line.warehouseCode }}</ng-template>
        <ng-template appColumn="onHand" header="On hand" let-line><span class="number">{{ count(line.onHand) }}</span></ng-template>
        <ng-template appActions let-line>
          @if (line.actions.canAdjust) {
            <button matButton type="button" (click)="adjust(line)"><mat-icon>tune</mat-icon>Adjust</button>
          }
          <button matButton type="button" (click)="history(line)"><mat-icon>history</mat-icon>History</button>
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
    .number {
      font-variant-numeric: tabular-nums;
    }
    .warehouse {
      width: 16rem;
      max-width: 100%;
    }
  `,
})
export class StockPage {
  private readonly api = inject(StockApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly table = viewChild<DataTable<StockFilters, StockItem, StockList>>(DataTable);
  private readonly session = inject(SessionService).state();

  protected readonly available = this.session.kind === 'signed-in' && this.session.user.userType !== 'platform';
  protected readonly allWarehouses = allWarehouses;
  protected readonly noFilters = noFilters;
  protected readonly filters = signal(noFilters);
  protected readonly warehouses = toSignal(
    this.available ? inject(WarehousesApi).all().pipe(catchError(() => of<WarehouseItem[]>([]))) : of<WarehouseItem[]>([]),
    { initialValue: [] },
  );
  protected readonly source: DataSource<StockFilters, StockItem, StockList> = {
    load: (request, options) => {
      const warehouseId = request.filters.warehouseId === allWarehouses ? null : request.filters.warehouseId;
      return this.api.list({ ...request, filters: { warehouseId } }, options);
    },
  };

  protected canReceive(): boolean {
    const table = this.table();
    return (table?.state() === 'loaded' || table?.state() === 'empty') && table.current()?.actions.canReceive === true;
  }

  protected count(value: number): string {
    return value.toLocaleString('en-US');
  }

  protected receive(): void {
    this.dialog
      .open<ReceiveDialog, undefined, ReceiveResult>(ReceiveDialog)
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.snackBar.open(
            `Received ${this.count(result.quantity)} of ${result.sku} in ${result.warehouseCode}. On hand there: ${this.count(result.onHand)}.`,
            undefined,
            { duration: snackDuration },
          );
          this.table()?.restart();
        }
      });
  }

  protected adjust(line: StockItem): void {
    const data: AdjustDialogData = {
      productId: line.productId,
      warehouseId: line.warehouseId,
      sku: line.sku,
      productName: line.productName,
      warehouseCode: line.warehouseCode,
      onHand: line.onHand,
    };
    this.dialog
      .open<AdjustDialog, AdjustDialogData, AdjustResult>(AdjustDialog, { data })
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.snackBar.open(
            `Adjusted ${result.sku} in ${result.warehouseCode} by ${this.count(result.quantity)}. On hand there: ${this.count(result.onHand)}.`,
            undefined,
            { duration: snackDuration },
          );
          this.table()?.restart();
        }
      });
  }

  protected history(line: StockItem): void {
    const data: StockHistoryData = {
      productId: line.productId,
      warehouseId: line.warehouseId,
      sku: line.sku,
      productName: line.productName,
      warehouseCode: line.warehouseCode,
    };
    this.dialog.open<StockHistory, StockHistoryData>(StockHistory, { data, width: '56rem' });
  }
}
