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
import { ProductDialog, ProductDialogData, ProductSaved } from './product-dialog';
import { ProductItem, ProductList, ProductsApi, productService } from './products-api';

interface StatusFilter {
  status: string | null;
}

const statusList = 'product-status';
const allStatuses = 'all';
const noFilters: StatusFilter = { status: 'active' };
const changeFailed = 'The product could not be changed. Please try again.';
const snackDuration = 5000;

@Component({
  selector: 'app-products-page',
  imports: [MatButtonModule, MatIconModule, PageHeader, LookupSelect, DataTable, DataColumn, DataActions, DataFilters],
  template: `
    @if (!available) {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Products">
        @if (canCreate()) {
          <button matButton="filled" type="button" (click)="create()"><mat-icon>add</mat-icon>Create product</button>
        }
      </app-page-header>
      <app-data-table
        [source]="source"
        noun="products"
        searchLabel="Search SKU or name"
        searchButtonLabel="Search products"
        wideSearch
        [searchMaxLength]="200"
        noneText="No products yet."
        [(filters)]="filters"
        [defaults]="noFilters"
      >
        <ng-container appFilters>
          <app-lookup-select
            data-filter="status"
            typeCode="product-status"
            label="Status"
            emptyLabel="All"
            [service]="service"
            [value]="filters().status"
            (valueChange)="filterStatus($event)"
          />
        </ng-container>
        <ng-template appColumn="sku" header="SKU" let-product>{{ product.sku }}</ng-template>
        <ng-template appColumn="name" header="Name" let-product><span class="name" [title]="product.name">{{ product.name }}</span></ng-template>
        <ng-template appColumn="price" header="Price" let-product>{{ product.price }} {{ product.currency }}</ng-template>
        <ng-template appColumn="status" header="Status" let-product>{{ statusName(product) }}</ng-template>
        <ng-template appActions let-product>
          @if (product.actions.canEdit) {
            <button matButton type="button" (click)="edit(product)"><mat-icon>edit</mat-icon>Edit</button>
          }
          @if (product.actions.canArchive) {
            <button matButton class="danger" type="button" (click)="archive(product)"><mat-icon>archive</mat-icon>Archive</button>
          }
          @if (product.actions.canRestore) {
            <button matButton type="button" (click)="restore(product)"><mat-icon>unarchive</mat-icon>Restore</button>
          }
        </ng-template>
      </app-data-table>
    }
  `,
  styles: `
    .name {
      display: block;
      max-width: 24rem;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
  `,
})
export class ProductsPage {
  private readonly api = inject(ProductsApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly table = viewChild<DataTable<StatusFilter, ProductItem, ProductList>>(DataTable);
  private readonly session = inject(SessionService).state();

  protected readonly available = this.session.kind === 'signed-in' && this.session.user.userType !== 'platform';
  protected readonly service = productService;
  protected readonly noFilters = noFilters;
  protected readonly filters = signal(noFilters);
  protected readonly statuses = toSignal(
    this.available ? inject(LookupsApi).values(statusList, { background: true }, productService).pipe(catchError(() => of([]))) : of([]),
    { initialValue: [] },
  );
  protected readonly source: DataSource<StatusFilter, ProductItem, ProductList> = {
    load: (request, options) => this.api.list({ ...request, filters: { status: request.filters.status ?? allStatuses } }, options),
  };

  protected canCreate(): boolean {
    const table = this.table();
    return (table?.state() === 'loaded' || table?.state() === 'empty') && table.current()?.actions.canCreate === true;
  }

  protected statusName(product: ProductItem): string {
    return this.statuses().find((status) => status.code === product.status)?.name ?? '';
  }

  protected filterStatus(value: LookupSelectValue): void {
    this.filters.set({ status: typeof value === 'string' ? value : null });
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
