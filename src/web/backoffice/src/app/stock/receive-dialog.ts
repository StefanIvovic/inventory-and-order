import { Component, computed, inject, signal } from '@angular/core';
import { FormField, ValidationError, form, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Subscription, firstValueFrom } from 'rxjs';
import { problemOf } from '../problems';
import { WarehouseItem, WarehousesApi } from '../warehouses/warehouses-api';
import { IdempotencyKeys } from './idempotency-key';
import { ProductMatch, ProductSearchApi } from './product-search-api';
import { StockApi } from './stock-api';

const productResults = 10;
const searchMaxLength = 200;
const quantityPattern = /^\d+$/;
const quantityMessage = 'Enter a whole number above zero.';
const genericFailure = 'The stock could not be received. Please try again.';

export interface ReceiveResult {
  sku: string;
  warehouseCode: string;
  quantity: number;
  onHand: number;
}

type LoadState = 'loading' | 'failed' | 'ready';
type SearchState = 'idle' | 'searching' | 'done' | 'failed';

@Component({
  selector: 'app-receive-dialog',
  imports: [MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatProgressBarModule, FormField],
  template: `
    <h2 mat-dialog-title>Receive stock</h2>
    <form novalidate (submit)="onSubmit($event)">
      <mat-dialog-content>
        @switch (load()) {
          @case ('loading') {
            <mat-progress-bar mode="indeterminate" aria-label="Loading the warehouses" />
          }
          @case ('failed') {
            <p>The warehouses could not be loaded.</p>
            <button mat-button type="button" (click)="start()">Try again</button>
          }
          @case ('ready') {
            @if (topError(); as message) {
              <p class="error" role="alert">{{ message }}</p>
            }
            <mat-form-field>
              <mat-label>Find a product by SKU or name</mat-label>
              <input
                matInput
                type="search"
                autocomplete="off"
                data-field="product-search"
                [maxLength]="searchMaxLength"
                [value]="productText()"
                (input)="typeProduct($event)"
                (keydown.enter)="searchProducts($event)"
              />
              <button matIconButton matSuffix type="button" aria-label="Search products" (click)="searchProducts()">
                <svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true">
                  <path fill="currentColor" d="M15.5 14h-.8l-.3-.3A6.5 6.5 0 1 0 14 15.5l.3.3v.8l5 5 1.5-1.5-5-5Zm-6 0A4.5 4.5 0 1 1 14 9.5 4.5 4.5 0 0 1 9.5 14Z" />
                </svg>
              </button>
            </mat-form-field>
            @switch (search()) {
              @case ('searching') {
                <mat-progress-bar mode="indeterminate" aria-label="Searching products" />
              }
              @case ('failed') {
                <p>Products could not be searched.</p>
              }
              @case ('done') {
                @if (products().length === 0) {
                  <p>No active product matches. A product created moments ago can take a few seconds to appear.</p>
                }
              }
            }
            @if (products().length > 0) {
              <mat-form-field>
                <mat-label>Product</mat-label>
                <mat-select data-field="product" [value]="productId()" (selectionChange)="chooseProduct($event.value)">
                  @for (option of products(); track option.id) {
                    <mat-option [value]="option.id">{{ option.sku }} · {{ option.name }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
              @if (moreFailed()) {
                <p>More products could not be loaded.</p>
                <button mat-button type="button" (click)="moreProducts()">Try again</button>
              } @else if (nextCursor()) {
                <button mat-button type="button" [disabled]="fetching()" (click)="moreProducts()">More products</button>
              }
            }
            @if (warehouses().length === 0) {
              <p>There is no active warehouse to receive into.</p>
            } @else {
              <mat-form-field>
                <mat-label>Warehouse</mat-label>
                <mat-select data-field="warehouse" [value]="warehouseId()" (selectionChange)="chooseWarehouse($event.value)">
                  @for (option of warehouses(); track option.id) {
                    <mat-option [value]="option.id">{{ option.code }} · {{ option.name }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
            }
            <mat-form-field>
              <mat-label>Quantity</mat-label>
              <input matInput inputmode="numeric" autocomplete="off" data-field="quantity" [formField]="f.quantity" />
              @for (error of f.quantity().errors(); track error.kind + error.message) {
                <mat-error>{{ error.message }}</mat-error>
              }
            </mat-form-field>
          }
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close [disabled]="f().submitting()">Cancel</button>
        <button mat-flat-button type="submit" [disabled]="!ready() || f().invalid() || f().submitting()">Receive</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    mat-dialog-content {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      min-width: min(30rem, 80vw);
    }
    .error {
      color: var(--mat-sys-error);
    }
  `,
})
export class ReceiveDialog {
  private readonly stock = inject(StockApi);
  private readonly productSearch = inject(ProductSearchApi);
  private readonly warehousesApi = inject(WarehousesApi);
  private readonly dialog = inject<MatDialogRef<ReceiveDialog, ReceiveResult>>(MatDialogRef);

  protected readonly searchMaxLength = searchMaxLength;
  protected readonly load = signal<LoadState>('loading');
  protected readonly warehouses = signal<WarehouseItem[]>([]);
  protected readonly warehouseId = signal<string | null>(null);
  protected readonly productText = signal('');
  protected readonly search = signal<SearchState>('idle');
  protected readonly products = signal<ProductMatch[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly fetching = signal(false);
  protected readonly moreFailed = signal(false);
  protected readonly productId = signal<string | null>(null);
  protected readonly model = signal({ quantity: '' });
  protected readonly topError = signal<string | null>(null);
  protected readonly ready = computed(() => this.load() === 'ready' && this.productId() !== null && this.warehouseId() !== null);

  protected readonly f = form(this.model, (path) => {
    validate(path.quantity, ({ value }) => {
      const quantity = value().trim();
      return quantityPattern.test(quantity) && Number(quantity) > 0 && Number.isSafeInteger(Number(quantity))
        ? undefined
        : { kind: 'quantity', message: quantityMessage };
    });
  });

  private readonly keys = new IdempotencyKeys();
  private searchedText = '';
  private request = Subscription.EMPTY;

  constructor() {
    this.start();
  }

  protected start(): void {
    this.load.set('loading');
    this.warehousesApi.all().subscribe({
      next: (all) => {
        const active = all.filter((warehouse) => warehouse.status === 'active');
        this.warehouses.set(active);
        if (active.length === 1) {
          this.warehouseId.set(active[0]!.id);
        }

        this.load.set('ready');
      },
      error: () => this.load.set('failed'),
    });
  }

  protected typeProduct(event: Event): void {
    this.productText.set((event.target as HTMLInputElement).value);
  }

  protected searchProducts(event?: Event): void {
    event?.preventDefault();
    this.request.unsubscribe();
    this.searchedText = this.productText();
    this.search.set('searching');
    this.fetching.set(false);
    this.moreFailed.set(false);
    this.request = this.productSearch.search({ q: this.searchedText, size: productResults, after: null }).subscribe({
      next: (list) => {
        this.products.set(list.items);
        this.nextCursor.set(list.nextCursor);
        this.productId.set(list.items.length === 1 ? list.items[0]!.id : null);
        this.search.set('done');
      },
      error: () => {
        this.products.set([]);
        this.nextCursor.set(null);
        this.productId.set(null);
        this.search.set('failed');
      },
    });
  }

  protected moreProducts(): void {
    const after = this.nextCursor();
    if (!after || this.fetching() || this.search() === 'searching') {
      return;
    }

    this.fetching.set(true);
    this.moreFailed.set(false);
    this.request = this.productSearch.search({ q: this.searchedText, size: productResults, after }).subscribe({
      next: (list) => {
        this.fetching.set(false);
        this.products.update((shown) => [...shown, ...list.items]);
        this.nextCursor.set(list.nextCursor);
      },
      error: () => {
        this.fetching.set(false);
        this.moreFailed.set(true);
      },
    });
  }

  protected chooseProduct(id: string): void {
    this.productId.set(id);
  }

  protected chooseWarehouse(id: string): void {
    this.warehouseId.set(id);
  }

  protected onSubmit(event: Event): void {
    event.preventDefault();
    void this.save();
  }

  private async save(): Promise<void> {
    const product = this.products().find((candidate) => candidate.id === this.productId());
    const warehouse = this.warehouses().find((candidate) => candidate.id === this.warehouseId());
    if (this.f().submitting() || !product || !warehouse) {
      return;
    }

    this.topError.set(null);
    await submit(this.f, async () => {
      const receipt = { productId: product.id, warehouseId: warehouse.id, quantity: Number(this.model().quantity.trim()) };
      const key = this.keys.keyFor(receipt);
      try {
        const answer = await firstValueFrom(this.stock.receive(receipt, key));
        this.dialog.close({ sku: product.sku, warehouseCode: warehouse.code, quantity: receipt.quantity, onHand: answer.onHand });
        return undefined;
      } catch (error) {
        return this.serviceErrors(error);
      }
    });
  }

  private serviceErrors(error: unknown): ValidationError.WithOptionalFieldTree[] {
    const problem = problemOf(error);
    const errors: ValidationError.WithOptionalFieldTree[] = [];
    const unplaced: string[] = [];
    for (const [field, messages] of Object.entries(problem?.errors ?? {})) {
      if (field === 'quantity') {
        errors.push({ kind: 'server', message: messages.join(' '), fieldTree: this.f.quantity });
      } else {
        unplaced.push(...messages);
      }
    }

    if (unplaced.length > 0) {
      this.topError.set(unplaced.join(' '));
    } else if (errors.length === 0) {
      this.topError.set(problem?.detail ?? genericFailure);
    }

    return errors;
  }
}
