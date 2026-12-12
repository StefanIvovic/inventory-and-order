import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { Observable } from 'rxjs';
import { PageHeader } from '../layout/page-header';
import { ConfirmData, ConfirmDialog } from '../confirm-dialog';
import { LookupSelect, LookupSelectValue } from '../lookups/lookup-select';
import { LookupValue, LookupsApi } from '../lookups/lookups-api';
import { messageOf, problemOf } from '../problems';
import { SessionService } from '../session/session.service';
import { WarehouseDialog, WarehouseDialogData } from './warehouse-dialog';
import { WarehouseItem, WarehouseList, WarehousesApi, inventoryService } from './warehouses-api';

const searchMaxLength = 200;
const pageSizes = [10, 25, 50];
const defaultSize = 25;
const statusList = 'warehouse-status';
const defaultStatus = 'active';
const allStatuses = 'all';
const changeFailed = 'The warehouse could not be changed. Please try again.';
const snackDuration = 5000;

type PageState = { kind: 'not-available' } | { kind: 'loading' } | { kind: 'no-access' } | { kind: 'error' } | { kind: 'loaded' };

@Component({
  selector: 'app-warehouses-page',
  imports: [MatTableModule, MatButtonModule, MatCardModule, MatIconModule, PageHeader, MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, LookupSelect],
  template: `
    @if (state().kind === 'not-available') {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Warehouses">
        @if (state().kind === 'loaded' && page()?.actions?.canCreate) {
          <button matButton="filled" type="button" (click)="create()"><mat-icon>add</mat-icon>Create warehouse</button>
        }
      </app-page-header>
      @switch (state().kind) {
        @case ('loading') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <mat-progress-bar mode="indeterminate" aria-label="Loading warehouses" />
            </div>
          </mat-card>
        }
        @case ('no-access') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>You don't have access to warehouses.</p>
            </div>
          </mat-card>
        }
        @case ('error') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>Warehouses could not be loaded.</p>
              <button matButton="outlined" type="button" (click)="start()"><mat-icon>refresh</mat-icon>Try again</button>
            </div>
          </mat-card>
        }
        @case ('loaded') {
          <mat-card appearance="outlined" class="filters-card">
            <div class="filters">
              <mat-form-field class="search">
                <mat-label>Search code or name</mat-label>
                <input
                  matInput
                  type="search"
                  data-filter="q"
                  [maxLength]="searchMaxLength"
                  [value]="searchText()"
                  (input)="typeSearch($event)"
                  (keydown.enter)="applySearch()"
                />
                <button matIconButton matSuffix type="button" aria-label="Search warehouses" (click)="applySearch()">
                  <mat-icon>search</mat-icon>
                </button>
              </mat-form-field>
              <app-lookup-select
                data-filter="status"
                typeCode="warehouse-status"
                label="Status"
                emptyLabel="All"
                [service]="service"
                [value]="status()"
                (valueChange)="filterStatus($event)"
              />
            </div>
          </mat-card>
          <mat-card appearance="outlined" class="list-card">
            @if (items().length === 0) {
              <div class="state">
                @if (filtered()) {
                  <p>No warehouses match these filters.</p>
                  <button matButton="outlined" type="button" (click)="clearFilters()"><mat-icon>filter_alt_off</mat-icon>Clear filters</button>
                } @else {
                  <p>No warehouses yet.</p>
                }
              </div>
            } @else {
              <table mat-table [dataSource]="items()">
                <ng-container matColumnDef="code">
                  <th mat-header-cell *matHeaderCellDef>Code</th>
                  <td mat-cell *matCellDef="let warehouse">{{ warehouse.code }}</td>
                </ng-container>
                <ng-container matColumnDef="name">
                  <th mat-header-cell *matHeaderCellDef>Name</th>
                  <td mat-cell *matCellDef="let warehouse" class="text" [title]="warehouse.name">{{ warehouse.name }}</td>
                </ng-container>
                <ng-container matColumnDef="address">
                  <th mat-header-cell *matHeaderCellDef>Address</th>
                  <td mat-cell *matCellDef="let warehouse" class="text" [title]="warehouse.address">{{ warehouse.address }}</td>
                </ng-container>
                <ng-container matColumnDef="status">
                  <th mat-header-cell *matHeaderCellDef>Status</th>
                  <td mat-cell *matCellDef="let warehouse">{{ statusName(warehouse) }}</td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef>Actions</th>
                  <td mat-cell *matCellDef="let warehouse">
                    @if (warehouse.actions.canEdit) {
                      <button matButton type="button" (click)="edit(warehouse)"><mat-icon>edit</mat-icon>Edit</button>
                    }
                    @if (warehouse.actions.canDeactivate) {
                      <button matButton class="danger" type="button" (click)="deactivate(warehouse)"><mat-icon>block</mat-icon>Deactivate</button>
                    }
                  </td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="columns"></tr>
                <tr mat-row *matRowDef="let row; columns: columns"></tr>
              </table>
            }
            <div class="paging">
              <mat-form-field class="size">
                <mat-label>Rows per page</mat-label>
                <mat-select data-filter="size" [value]="size()" (selectionChange)="resize($event.value)">
                  @for (option of sizes; track option) {
                    <mat-option [value]="option">{{ option }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
              <span class="range">{{ range() }}</span>
              <button matButton type="button" [disabled]="index() === 0 || fetching()" (click)="previous()"><mat-icon>chevron_left</mat-icon>Previous</button>
              <button matButton type="button" [disabled]="!page()?.nextCursor || fetching()" (click)="next()">Next<mat-icon iconPositionEnd>chevron_right</mat-icon></button>
            </div>
          </mat-card>
        }
      }
    }
  `,
  styles: `
    .text {
      max-width: 24rem;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
    .search {
      width: 20rem;
      max-width: 100%;
    }
  `,
})
export class WarehousesPage {
  private readonly api = inject(WarehousesApi);
  private readonly lookups = inject(LookupsApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly session = inject(SessionService);

  protected readonly service = inventoryService;
  protected readonly columns = ['code', 'name', 'address', 'status', 'actions'];
  protected readonly sizes = pageSizes;
  protected readonly searchMaxLength = searchMaxLength;
  protected readonly state = signal<PageState>({ kind: 'loading' });
  protected readonly statuses = signal<LookupValue[]>([]);
  protected readonly searchText = signal('');
  protected readonly query = signal('');
  protected readonly status = signal<string | null>(defaultStatus);
  protected readonly size = signal(defaultSize);
  protected readonly index = signal(0);
  protected readonly page = signal<WarehouseList | null>(null);
  protected readonly total = signal<number | null>(null);
  protected readonly fetching = signal(false);

  private cursors: (string | null)[] = [null];
  private readonly cache = new Map<string, WarehouseList>();
  private generation = 0;
  private statusesRequested = false;

  protected readonly items = computed(() => this.page()?.items ?? []);
  protected readonly filtered = computed(() => this.query() !== '' || this.status() !== defaultStatus);

  protected readonly range = computed(() => {
    const count = this.items().length;
    if (count === 0) {
      return '';
    }

    const from = this.index() * this.size() + 1;
    const to = from + count - 1;
    const total = this.total();
    return total === null ? `${from}–${to}` : `${from}–${to} of ${total.toLocaleString('en-US')} warehouses`;
  });

  constructor() {
    const state = this.session.state();
    if (state.kind === 'signed-in' && state.user.userType !== 'platform') {
      this.start();
    } else {
      this.state.set({ kind: 'not-available' });
    }
  }

  protected start(): void {
    this.state.set({ kind: 'loading' });
    this.loadStatuses();
    this.restart();
  }

  protected statusName(warehouse: WarehouseItem): string {
    return this.statuses().find((status) => status.code === warehouse.status)?.name ?? '';
  }

  protected typeSearch(event: Event): void {
    this.searchText.set((event.target as HTMLInputElement).value);
  }

  protected applySearch(): void {
    this.query.set(this.searchText().trim());
    this.restart();
  }

  protected filterStatus(value: LookupSelectValue): void {
    this.status.set(typeof value === 'string' ? value : null);
    this.restart();
  }

  protected clearFilters(): void {
    this.searchText.set('');
    this.query.set('');
    this.status.set(defaultStatus);
    this.restart();
  }

  protected resize(size: number): void {
    this.size.set(size);
    this.restart();
  }

  protected next(): void {
    const after = this.page()?.nextCursor;
    if (!after) {
      return;
    }

    this.cursors = [...this.cursors.slice(0, this.index() + 1), after];
    this.index.update((index) => index + 1);
    this.open(after, false);
  }

  protected previous(): void {
    if (this.index() === 0) {
      return;
    }

    this.index.update((index) => index - 1);
    this.open(this.cursors[this.index()] ?? null, false);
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
          destructive: true, confirm: 'Deactivate',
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
          this.restart();
        }
      });
  }

  private change(action: Observable<void>, done: string): void {
    action.subscribe({
      next: () => {
        this.snackBar.open(done, undefined, { duration: snackDuration });
        this.restart();
      },
      error: (error: unknown) => {
        this.snackBar.open(messageOf(error, changeFailed), undefined, { duration: snackDuration });
        this.restart();
      },
    });
  }

  private loadStatuses(): void {
    if (this.statusesRequested) {
      return;
    }

    this.statusesRequested = true;
    this.lookups.values(statusList, { background: true }, inventoryService).subscribe({
      next: (statuses) => this.statuses.set(statuses),
      error: () => this.statuses.set([]),
    });
  }

  private restart(): void {
    this.cursors = [null];
    this.index.set(0);
    this.cache.clear();
    this.total.set(null);
    this.open(null, true);
  }

  private open(after: string | null, includeTotal: boolean): void {
    const cached = this.cache.get(this.key(after));
    if (cached && !includeTotal) {
      this.show(after, cached, false);
      return;
    }

    const generation = ++this.generation;
    this.fetching.set(true);
    this.api.list(this.request(after, includeTotal)).subscribe({
      next: (list) => {
        if (generation === this.generation) {
          this.fetching.set(false);
          this.state.set({ kind: 'loaded' });
          this.show(after, list, includeTotal);
        }
      },
      error: (error: unknown) => {
        if (generation !== this.generation) {
          return;
        }

        this.fetching.set(false);
        const problem = problemOf(error);
        if (after !== null && problem?.code === 'invalid-cursor') {
          this.restart();
        } else {
          this.state.set({ kind: problem?.status === 403 ? 'no-access' : 'error' });
        }
      },
    });
  }

  private show(after: string | null, list: WarehouseList, withTotal: boolean): void {
    this.cache.set(this.key(after), list);
    this.page.set(list);
    if (withTotal) {
      this.total.set(list.total ?? null);
    }

    this.prefetch(list.nextCursor);
  }

  private prefetch(after: string | null): void {
    if (!after || this.cache.has(this.key(after))) {
      return;
    }

    const key = this.key(after);
    this.api.list(this.request(after, false), { background: true }).subscribe({
      next: (list) => this.cache.set(key, list),
      error: () => undefined,
    });
  }

  private request(after: string | null, includeTotal: boolean) {
    return { q: this.query(), status: this.status() ?? allStatuses, size: this.size(), after, includeTotal };
  }

  private key(after: string | null): string {
    return JSON.stringify({ q: this.query(), status: this.status(), size: this.size(), after });
  }
}
