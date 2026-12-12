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
import { ProductDialog, ProductDialogData, ProductSaved } from './product-dialog';
import { ProductItem, ProductList, ProductsApi, productService } from './products-api';

const searchMaxLength = 200;
const pageSizes = [10, 25, 50];
const defaultSize = 25;
const statusList = 'product-status';
const defaultStatus = 'active';
const allStatuses = 'all';
const changeFailed = 'The product could not be changed. Please try again.';
const snackDuration = 5000;

type PageState = { kind: 'not-available' } | { kind: 'loading' } | { kind: 'no-access' } | { kind: 'error' } | { kind: 'loaded' };

@Component({
  selector: 'app-products-page',
  imports: [MatTableModule, MatButtonModule, MatCardModule, MatIconModule, PageHeader, MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule, LookupSelect],
  template: `
    @if (state().kind === 'not-available') {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Products">
        @if (state().kind === 'loaded' && page()?.actions?.canCreate) {
          <button matButton="filled" type="button" (click)="create()"><mat-icon>add</mat-icon>Create product</button>
        }
      </app-page-header>
      @switch (state().kind) {
        @case ('loading') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <mat-progress-bar mode="indeterminate" aria-label="Loading products" />
            </div>
          </mat-card>
        }
        @case ('no-access') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>You don't have access to products.</p>
            </div>
          </mat-card>
        }
        @case ('error') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>Products could not be loaded.</p>
              <button matButton="outlined" type="button" (click)="start()"><mat-icon>refresh</mat-icon>Try again</button>
            </div>
          </mat-card>
        }
        @case ('loaded') {
          <mat-card appearance="outlined" class="filters-card">
            <div class="filters">
              <mat-form-field class="search">
                <mat-label>Search SKU or name</mat-label>
                <input
                  matInput
                  type="search"
                  data-filter="q"
                  [maxLength]="searchMaxLength"
                  [value]="searchText()"
                  (input)="typeSearch($event)"
                  (keydown.enter)="applySearch()"
                />
                <button matIconButton matSuffix type="button" aria-label="Search products" (click)="applySearch()">
                  <mat-icon>search</mat-icon>
                </button>
              </mat-form-field>
              <app-lookup-select
                data-filter="status"
                typeCode="product-status"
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
                  <p>No products match these filters.</p>
                  <button matButton="outlined" type="button" (click)="clearFilters()"><mat-icon>filter_alt_off</mat-icon>Clear filters</button>
                } @else {
                  <p>No products yet.</p>
                }
              </div>
            } @else {
              <table mat-table [dataSource]="items()">
                <ng-container matColumnDef="sku">
                  <th mat-header-cell *matHeaderCellDef>SKU</th>
                  <td mat-cell *matCellDef="let product">{{ product.sku }}</td>
                </ng-container>
                <ng-container matColumnDef="name">
                  <th mat-header-cell *matHeaderCellDef>Name</th>
                  <td mat-cell *matCellDef="let product" class="name" [title]="product.name">{{ product.name }}</td>
                </ng-container>
                <ng-container matColumnDef="price">
                  <th mat-header-cell *matHeaderCellDef>Price</th>
                  <td mat-cell *matCellDef="let product">{{ product.price }} {{ product.currency }}</td>
                </ng-container>
                <ng-container matColumnDef="status">
                  <th mat-header-cell *matHeaderCellDef>Status</th>
                  <td mat-cell *matCellDef="let product">{{ statusName(product) }}</td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef>Actions</th>
                  <td mat-cell *matCellDef="let product">
                    @if (product.actions.canEdit) {
                      <button matButton type="button" (click)="edit(product)"><mat-icon>edit</mat-icon>Edit</button>
                    }
                    @if (product.actions.canArchive) {
                      <button matButton class="danger" type="button" (click)="archive(product)"><mat-icon>archive</mat-icon>Archive</button>
                    }
                    @if (product.actions.canRestore) {
                      <button matButton type="button" (click)="restore(product)"><mat-icon>unarchive</mat-icon>Restore</button>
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
    .name {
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
export class ProductsPage {
  private readonly api = inject(ProductsApi);
  private readonly lookups = inject(LookupsApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly session = inject(SessionService);

  protected readonly service = productService;
  protected readonly columns = ['sku', 'name', 'price', 'status', 'actions'];
  protected readonly sizes = pageSizes;
  protected readonly searchMaxLength = searchMaxLength;
  protected readonly state = signal<PageState>({ kind: 'loading' });
  protected readonly statuses = signal<LookupValue[]>([]);
  protected readonly searchText = signal('');
  protected readonly query = signal('');
  protected readonly status = signal<string | null>(defaultStatus);
  protected readonly size = signal(defaultSize);
  protected readonly index = signal(0);
  protected readonly page = signal<ProductList | null>(null);
  protected readonly total = signal<number | null>(null);
  protected readonly fetching = signal(false);

  private cursors: (string | null)[] = [null];
  private readonly cache = new Map<string, ProductList>();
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
    return total === null ? `${from}–${to}` : `${from}–${to} of ${total.toLocaleString('en-US')} products`;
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

  protected statusName(product: ProductItem): string {
    return this.statuses().find((status) => status.code === product.status)?.name ?? '';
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

  protected edit(product: ProductItem): void {
    this.openDialog({ id: product.id });
  }

  protected archive(product: ProductItem): void {
    this.dialog
      .open<ConfirmDialog, ConfirmData, boolean>(ConfirmDialog, {
        data: { title: 'Archive product', text: `Archive ${product.sku}? You can restore it later.`, destructive: true, confirm: 'Archive' },
      })
      .afterClosed()
      .subscribe((confirmed) => {
        if (confirmed) {
          this.change(this.api.archive(product.id), `Product ${product.sku} archived.`);
        }
      });
  }

  protected restore(product: ProductItem): void {
    this.change(this.api.restore(product.id), `Product ${product.sku} restored.`);
  }

  private openDialog(data: ProductDialogData): void {
    this.dialog
      .open<ProductDialog, ProductDialogData, ProductSaved>(ProductDialog, { data })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) {
          const stock = saved.firstStock ? ` with ${saved.firstStock.quantity.toLocaleString('en-US')} in ${saved.firstStock.warehouseCode}` : '';
          this.snackBar.open(`Product ${saved.sku} saved${stock}.`, undefined, { duration: snackDuration });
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
    this.lookups.values(statusList, { background: true }, productService).subscribe({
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

  private show(after: string | null, list: ProductList, withTotal: boolean): void {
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
