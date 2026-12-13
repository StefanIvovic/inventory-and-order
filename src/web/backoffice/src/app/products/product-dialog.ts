import { Component, computed, inject, signal } from '@angular/core';
import { FormField, ValidationError, form, maxLength, readonly, required, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom, forkJoin, map, of } from 'rxjs';
import { CurrenciesApi } from '../currencies/currencies-api';
import { LookupSelect, LookupSelectValue, LookupSource } from '../lookups/lookup-select';
import { problemOf } from '../problems';
import { IdempotencyKeys } from '../stock/idempotency-key';
import { StockApi, StockReceipt } from '../stock/stock-api';
import { WarehouseItem, WarehousesApi } from '../warehouses/warehouses-api';
import { ProductsApi } from './products-api';

const skuPattern = /^[A-Za-z0-9._-]{1,64}$/;
const pricePattern = /^\d+(\.\d+)?$/;
const nameMaxLength = 200;
const descriptionMaxLength = 2000;
const genericFailure = 'The product could not be saved. Please try again.';
const quantityPattern = /^\d+$/;
const quantityMessage = 'Enter a whole number above zero, or leave it empty.';
const stockFailure = 'The stock could not be received.';
const notYetKnown = 'not-found';
const retryDelay = 500;
const currencyNamesSize = 100;
const retryWindow = 5000;
const receiveAttempts = retryWindow / retryDelay + 1;

export interface ProductSaved {
  sku: string;
  firstStock: { quantity: number; warehouseCode: string } | null;
}

interface CreatedWithoutStock {
  sku: string;
  receipt: StockReceipt;
  warehouseCode: string;
}

function firstQuantityOf(text: string): number | null | undefined {
  const trimmed = text.trim();
  if (trimmed === '') {
    return null;
  }

  const value = Number(trimmed);
  return quantityPattern.test(trimmed) && value > 0 && Number.isSafeInteger(value) ? value : undefined;
}

function pause(milliseconds: number): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, milliseconds));
}

export interface ProductDialogData {
  id: string | null;
}

interface ProductModel {
  sku: string;
  name: string;
  description: string;
  price: string;
  currency: string;
  firstQuantity: string;
}

type FieldName = 'sku' | 'name' | 'description' | 'price';

type LoadState = 'loading' | 'failed' | 'ready';

@Component({
  selector: 'app-product-dialog',
  imports: [MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatProgressBarModule, FormField, LookupSelect],
  template: `
    <h2 mat-dialog-title>{{ editing ? 'Edit product' : 'Create product' }}</h2>
    <form novalidate (submit)="onSubmit($event)">
      <mat-dialog-content>
        @switch (load()) {
          @case ('loading') {
            <mat-progress-bar mode="indeterminate" aria-label="Loading the product form" />
          }
          @case ('failed') {
            <p>The product form could not be loaded.</p>
            <button mat-button type="button" (click)="start()">Try again</button>
          }
          @case ('ready') {
            @if (topError(); as message) {
              <p class="error" role="alert">{{ message }}</p>
            }
            @if (!withoutStock()) {
              <mat-form-field>
                <mat-label>SKU</mat-label>
                <input matInput autocomplete="off" data-field="sku" [formField]="f.sku" />
                @if (!editing) {
                  <mat-hint>Up to 64 letters, digits, dots, hyphens or underscores; fixed once created</mat-hint>
                }
                @for (error of f.sku().errors(); track error.kind + error.message) {
                  <mat-error>{{ error.message }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field>
                <mat-label>Name</mat-label>
                <input matInput autocomplete="off" data-field="name" [formField]="f.name" />
                @for (error of f.name().errors(); track error.kind + error.message) {
                  <mat-error>{{ error.message }}</mat-error>
                }
              </mat-form-field>
              <mat-form-field>
                <mat-label>Description</mat-label>
                <textarea matInput rows="4" data-field="description" [formField]="f.description"></textarea>
                @for (error of f.description().errors(); track error.kind + error.message) {
                  <mat-error>{{ error.message }}</mat-error>
                }
              </mat-form-field>
              <div class="price">
                <mat-form-field>
                  <mat-label>Price</mat-label>
                  <input matInput inputmode="decimal" autocomplete="off" data-field="price" [formField]="f.price" />
                  @for (error of f.price().errors(); track error.kind + error.message) {
                    <mat-error>{{ error.message }}</mat-error>
                  }
                </mat-form-field>
                <app-lookup-select
                  data-field="currency"
                  label="Currency"
                  required
                  [source]="currencySource"
                  [value]="model().currency || null"
                  (valueChange)="chooseCurrency($event)"
                />
              </div>
              @if (stockWarehouses().length > 0) {
                <h3>First stock (optional)</h3>
                <div class="price">
                  <mat-form-field>
                    <mat-label>Quantity</mat-label>
                    <input matInput inputmode="numeric" autocomplete="off" data-field="firstQuantity" [formField]="f.firstQuantity" />
                    @for (error of f.firstQuantity().errors(); track error.kind + error.message) {
                      <mat-error>{{ error.message }}</mat-error>
                    }
                  </mat-form-field>
                  <mat-form-field>
                    <mat-label>Warehouse</mat-label>
                    <mat-select data-field="firstWarehouse" [value]="stockWarehouseId()" (selectionChange)="chooseStockWarehouse($event.value)">
                      @for (option of stockWarehouses(); track option.id) {
                        <mat-option [value]="option.id">{{ option.code }} · {{ option.name }}</mat-option>
                      }
                    </mat-select>
                  </mat-form-field>
                </div>
              }
            }
          }
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        @if (withoutStock(); as created) {
          <button mat-button type="button" [disabled]="receiving()" (click)="closeWithoutStock(created)">Close</button>
          <button mat-flat-button type="button" [disabled]="receiving()" (click)="retryReceiving(created)">Retry receiving</button>
        } @else {
          <button mat-button type="button" mat-dialog-close [disabled]="f().submitting()">Cancel</button>
          <button mat-flat-button type="submit" [disabled]="!ready() || f().invalid() || f().submitting()">{{ editing ? 'Save' : 'Create' }}</button>
        }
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
    .price {
      display: flex;
      gap: 1rem;
    }
    .price mat-form-field {
      flex: 1;
    }
    h3 {
      margin: 0.5rem 0 0;
      font: var(--mat-sys-title-small);
    }
    .error {
      color: var(--mat-sys-error);
    }
  `,
})
export class ProductDialog {
  private readonly products = inject(ProductsApi);
  private readonly currenciesApi = inject(CurrenciesApi);
  private readonly stockApi = inject(StockApi);
  private readonly warehousesApi = inject(WarehousesApi);
  private readonly dialog = inject<MatDialogRef<ProductDialog, ProductSaved>>(MatDialogRef);
  private readonly data = inject<ProductDialogData>(MAT_DIALOG_DATA);

  protected readonly editing = this.data.id !== null;
  protected readonly load = signal<LoadState>('loading');
  protected readonly currencySource: LookupSource = {
    page: (request, options) => {
      const codes = request.codes ?? [];
      const q = codes.length === 1 ? codes[0]! : (request.q ?? '');
      const size = codes.length > 0 ? currencyNamesSize : request.size;
      return this.currenciesApi.list({ q, filters: {}, size, after: request.after ?? null, includeTotal: false }, options).pipe(
        map((list) => ({
          items: list.items
            .filter((currency) => codes.length === 0 || codes.includes(currency.code))
            .map((currency) => ({ id: currency.code, code: currency.code, name: `${currency.code} · ${currency.name}` })),
          nextCursor: codes.length > 0 ? null : list.nextCursor,
        })),
      );
    },
  };
  protected readonly model = signal<ProductModel>({ sku: '', name: '', description: '', price: '', currency: '', firstQuantity: '' });
  protected readonly topError = signal<string | null>(null);
  protected readonly stockWarehouses = signal<WarehouseItem[]>([]);
  protected readonly stockWarehouseId = signal<string | null>(null);
  protected readonly withoutStock = signal<CreatedWithoutStock | null>(null);
  protected readonly receiving = signal(false);
  protected readonly ready = computed(
    () =>
      this.load() === 'ready' &&
      this.model().currency !== '' &&
      (firstQuantityOf(this.model().firstQuantity) === null || this.stockWarehouseId() !== null),
  );

  protected readonly f = form(this.model, (path) => {
    readonly(path.sku, { when: () => this.editing });
    required(path.sku, { message: 'Required.' });
    validate(path.sku, ({ value }) => {
      const sku = value().trim();
      return sku === '' || skuPattern.test(sku) ? undefined : { kind: 'sku', message: 'Use 1–64 letters, digits, dots, hyphens or underscores.' };
    });
    required(path.name, { message: 'Required.' });
    maxLength(path.name, nameMaxLength, { message: `At most ${nameMaxLength} characters.` });
    maxLength(path.description, descriptionMaxLength, { message: `At most ${descriptionMaxLength} characters.` });
    required(path.price, { message: 'Required.' });
    validate(path.price, ({ value }) => {
      const price = value().trim();
      return price === '' || pricePattern.test(price) ? undefined : { kind: 'price', message: 'Enter a number of at least 0.' };
    });
    validate(path.firstQuantity, ({ value }) => (firstQuantityOf(value()) === undefined ? { kind: 'quantity', message: quantityMessage } : undefined));
  });

  private readonly keys = new IdempotencyKeys();

  constructor() {
    this.start();
    if (!this.editing) {
      this.offerFirstStock();
    }
  }

  private offerFirstStock(): void {
    this.stockApi.list({ q: '', filters: { warehouseId: null }, size: 1, after: null, includeTotal: false }, { background: true }).subscribe({
      next: (list) => {
        if (!list.actions?.canReceive) {
          return;
        }

        this.warehousesApi.all().subscribe({
          next: (all) => {
            const active = all.filter((warehouse) => warehouse.status === 'active');
            this.stockWarehouses.set(active);
            if (active.length === 1) {
              this.stockWarehouseId.set(active[0]!.id);
            }
          },
          error: () => this.stockWarehouses.set([]),
        });
      },
      error: () => this.stockWarehouses.set([]),
    });
  }

  protected chooseStockWarehouse(id: string): void {
    this.stockWarehouseId.set(id);
  }

  protected closeWithoutStock(created: CreatedWithoutStock): void {
    this.dialog.close({ sku: created.sku, firstStock: null });
  }

  protected retryReceiving(created: CreatedWithoutStock): void {
    void this.receiveFirstStock(created);
  }

  protected start(): void {
    this.load.set('loading');
    const id = this.data.id;
    const currencies = this.currenciesApi.list({ q: '', filters: {}, size: 1, after: null, includeTotal: false });
    forkJoin({ currencies, product: id ? this.products.get(id) : of(null) }).subscribe({
      next: ({ currencies, product }) => {
        if (product) {
          this.model.set({
            sku: product.sku,
            name: product.name,
            description: product.description ?? '',
            price: String(product.price),
            currency: product.currency,
            firstQuantity: '',
          });
        } else {
          const preferred = currencies.defaultCurrency?.code ?? currencies.items[0]?.code ?? '';
          this.model.update((model) => ({ ...model, currency: preferred }));
        }

        this.load.set('ready');
      },
      error: () => this.load.set('failed'),
    });
  }

  protected chooseCurrency(value: LookupSelectValue): void {
    this.model.update((model) => ({ ...model, currency: typeof value === 'string' ? value : '' }));
  }

  protected onSubmit(event: Event): void {
    event.preventDefault();
    void this.save();
  }

  private async save(): Promise<void> {
    if (this.f().submitting() || !this.ready()) {
      return;
    }

    this.topError.set(null);
    await submit(this.f, async () => {
      const value = this.model();
      const change = {
        name: value.name.trim(),
        description: value.description.trim() === '' ? null : value.description.trim(),
        price: Number(value.price.trim()),
        currency: value.currency,
      };
      try {
        const sku = value.sku.trim();
        if (this.data.id) {
          await firstValueFrom(this.products.update(this.data.id, change));
          this.dialog.close({ sku, firstStock: null });
          return undefined;
        }

        const created = await firstValueFrom(this.products.create({ sku, ...change }));
        const quantity = firstQuantityOf(value.firstQuantity);
        const warehouse = this.stockWarehouses().find((candidate) => candidate.id === this.stockWarehouseId());
        if (!quantity || !warehouse) {
          this.dialog.close({ sku, firstStock: null });
          return undefined;
        }

        await this.receiveFirstStock({ sku, receipt: { productId: created.id, warehouseId: warehouse.id, quantity }, warehouseCode: warehouse.code });
        return undefined;
      } catch (error) {
        return this.serviceErrors(error);
      }
    });
  }

  private async receiveFirstStock(created: CreatedWithoutStock): Promise<void> {
    this.receiving.set(true);
    this.topError.set(null);
    const key = this.keys.keyFor(created.receipt);
    for (let attempt = 1; ; attempt++) {
      try {
        await firstValueFrom(this.stockApi.receive(created.receipt, key));
        this.dialog.close({ sku: created.sku, firstStock: { quantity: created.receipt.quantity, warehouseCode: created.warehouseCode } });
        return;
      } catch (error) {
        const problem = problemOf(error);
        if (problem?.code === notYetKnown && attempt < receiveAttempts) {
          await pause(retryDelay);
          continue;
        }

        this.withoutStock.set(created);
        this.topError.set(`The product ${created.sku} was created without stock. ${problem?.detail ?? stockFailure}`);
        this.receiving.set(false);
        return;
      }
    }
  }

  private serviceErrors(error: unknown): ValidationError.WithOptionalFieldTree[] {
    const problem = problemOf(error);
    const errors: ValidationError.WithOptionalFieldTree[] = [];
    const unplaced: string[] = [];
    for (const [field, messages] of Object.entries(problem?.errors ?? {})) {
      if (this.isField(field)) {
        errors.push({ kind: 'server', message: messages.join(' '), fieldTree: this.f[field] });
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

  private isField(name: string): name is FieldName {
    return name === 'sku' || name === 'name' || name === 'description' || name === 'price';
  }
}
