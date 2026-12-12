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
import { PageHeader } from '../layout/page-header';
import { problemOf } from '../problems';
import { SessionService } from '../session/session.service';
import { WarehouseItem, WarehousesApi } from '../warehouses/warehouses-api';
import { AdjustDialog, AdjustDialogData, AdjustResult } from './adjust-dialog';
import { ReceiveDialog, ReceiveResult } from './receive-dialog';
import { StockApi, StockItem, StockList } from './stock-api';
import { StockHistory, StockHistoryData } from './stock-history';

const searchMaxLength = 200;
const pageSizes = [10, 25, 50];
const defaultSize = 25;
const snackDuration = 5000;
const allWarehouses = 'all';

type PageState = { kind: 'not-available' } | { kind: 'loading' } | { kind: 'no-access' } | { kind: 'error' } | { kind: 'loaded' };

@Component({
  selector: 'app-stock-page',
  imports: [MatTableModule, MatButtonModule, MatCardModule, MatIconModule, PageHeader, MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule],
  template: `
    @if (state().kind === 'not-available') {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Stock">
        @if (state().kind === 'loaded' && page()?.actions?.canReceive) {
          <button matButton="filled" type="button" (click)="receive()"><mat-icon>move_to_inbox</mat-icon>Receive stock</button>
        }
      </app-page-header>
      @switch (state().kind) {
        @case ('loading') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <mat-progress-bar mode="indeterminate" aria-label="Loading stock" />
            </div>
          </mat-card>
        }
        @case ('no-access') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>You don't have access to stock.</p>
            </div>
          </mat-card>
        }
        @case ('error') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>Stock could not be loaded.</p>
              <button matButton="outlined" type="button" (click)="start()"><mat-icon>refresh</mat-icon>Try again</button>
            </div>
          </mat-card>
        }
        @case ('loaded') {
          <mat-card appearance="outlined" class="filters-card">
            <div class="filters">
              <mat-form-field class="search">
                <mat-label>Search SKU or product name</mat-label>
                <input
                  matInput
                  type="search"
                  data-filter="q"
                  [maxLength]="searchMaxLength"
                  [value]="searchText()"
                  (input)="typeSearch($event)"
                  (keydown.enter)="applySearch()"
                />
                <button matIconButton matSuffix type="button" aria-label="Search stock" (click)="applySearch()">
                  <mat-icon>search</mat-icon>
                </button>
              </mat-form-field>
              <mat-form-field class="warehouse">
                <mat-label>Warehouse</mat-label>
                <mat-select data-filter="warehouse" [value]="warehouseId()" (selectionChange)="filterWarehouse($event.value)">
                  <mat-option [value]="allWarehouses">All warehouses</mat-option>
                  @for (option of warehouses(); track option.id) {
                    <mat-option [value]="option.id">{{ option.code }} · {{ option.name }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
            </div>
          </mat-card>
          <mat-card appearance="outlined" class="list-card">
            @if (items().length === 0) {
              <div class="state">
                @if (filtered()) {
                  <p>No stock matches these filters.</p>
                  <button matButton="outlined" type="button" (click)="clearFilters()"><mat-icon>filter_alt_off</mat-icon>Clear filters</button>
                } @else {
                  <p>No stock yet.</p>
                }
              </div>
            } @else {
              <table mat-table [dataSource]="items()">
                <ng-container matColumnDef="sku">
                  <th mat-header-cell *matHeaderCellDef>SKU</th>
                  <td mat-cell *matCellDef="let line">{{ line.sku }}</td>
                </ng-container>
                <ng-container matColumnDef="product">
                  <th mat-header-cell *matHeaderCellDef>Product</th>
                  <td mat-cell *matCellDef="let line" class="text" [title]="line.productName">{{ line.productName }}</td>
                </ng-container>
                <ng-container matColumnDef="warehouse">
                  <th mat-header-cell *matHeaderCellDef>Warehouse</th>
                  <td mat-cell *matCellDef="let line">{{ line.warehouseCode }}</td>
                </ng-container>
                <ng-container matColumnDef="onHand">
                  <th mat-header-cell *matHeaderCellDef>On hand</th>
                  <td mat-cell *matCellDef="let line" class="number">{{ count(line.onHand) }}</td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef>Actions</th>
                  <td mat-cell *matCellDef="let line">
                    @if (line.actions.canAdjust) {
                      <button matButton type="button" (click)="adjust(line)"><mat-icon>tune</mat-icon>Adjust</button>
                    }
                    <button matButton type="button" (click)="history(line)"><mat-icon>history</mat-icon>History</button>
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
    .number {
      font-variant-numeric: tabular-nums;
    }
    .search {
      width: 20rem;
      max-width: 100%;
    }
    .warehouse {
      width: 16rem;
      max-width: 100%;
    }
  `,
})
export class StockPage {
  private readonly api = inject(StockApi);
  private readonly warehousesApi = inject(WarehousesApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly session = inject(SessionService);

  protected readonly columns = ['sku', 'product', 'warehouse', 'onHand', 'actions'];
  protected readonly allWarehouses = allWarehouses;
  protected readonly sizes = pageSizes;
  protected readonly searchMaxLength = searchMaxLength;
  protected readonly state = signal<PageState>({ kind: 'loading' });
  protected readonly warehouses = signal<WarehouseItem[]>([]);
  protected readonly searchText = signal('');
  protected readonly query = signal('');
  protected readonly warehouseId = signal(allWarehouses);
  protected readonly size = signal(defaultSize);
  protected readonly index = signal(0);
  protected readonly page = signal<StockList | null>(null);
  protected readonly total = signal<number | null>(null);
  protected readonly fetching = signal(false);

  private cursors: (string | null)[] = [null];
  private readonly cache = new Map<string, StockList>();
  private generation = 0;
  private warehousesRequested = false;

  protected readonly items = computed(() => this.page()?.items ?? []);
  protected readonly filtered = computed(() => this.query() !== '' || this.warehouseId() !== allWarehouses);

  protected readonly range = computed(() => {
    const count = this.items().length;
    if (count === 0) {
      return '';
    }

    const from = this.index() * this.size() + 1;
    const to = from + count - 1;
    const total = this.total();
    return total === null ? `${from}–${to}` : `${from}–${to} of ${total.toLocaleString('en-US')} rows`;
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
    this.loadWarehouses();
    this.restart();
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
          this.restart();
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
          this.restart();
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

  protected typeSearch(event: Event): void {
    this.searchText.set((event.target as HTMLInputElement).value);
  }

  protected applySearch(): void {
    this.query.set(this.searchText().trim());
    this.restart();
  }

  protected filterWarehouse(id: string): void {
    this.warehouseId.set(id);
    this.restart();
  }

  protected clearFilters(): void {
    this.searchText.set('');
    this.query.set('');
    this.warehouseId.set(allWarehouses);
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

  private loadWarehouses(): void {
    if (this.warehousesRequested) {
      return;
    }

    this.warehousesRequested = true;
    this.warehousesApi.all().subscribe({
      next: (warehouses) => this.warehouses.set(warehouses),
      error: () => this.warehouses.set([]),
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

  private show(after: string | null, list: StockList, withTotal: boolean): void {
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
    const warehouseId = this.warehouseId();
    return { q: this.query(), warehouseId: warehouseId === allWarehouses ? null : warehouseId, size: this.size(), after, includeTotal };
  }

  private key(after: string | null): string {
    return JSON.stringify({ q: this.query(), warehouseId: this.warehouseId(), size: this.size(), after });
  }
}
