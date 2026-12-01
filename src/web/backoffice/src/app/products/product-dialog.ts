import { Component, computed, inject, signal } from '@angular/core';
import { FormField, ValidationError, form, maxLength, readonly, required, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom, forkJoin, of } from 'rxjs';
import { CurrenciesApi, CurrencyItem } from '../currencies/currencies-api';
import { problemOf } from '../problems';
import { ProductsApi } from './products-api';

const skuPattern = /^[A-Za-z0-9._-]{1,64}$/;
const pricePattern = /^\d+(\.\d+)?$/;
const nameMaxLength = 200;
const descriptionMaxLength = 2000;
const genericFailure = 'The product could not be saved. Please try again.';

export interface ProductDialogData {
  id: string | null;
}

interface ProductModel {
  sku: string;
  name: string;
  description: string;
  price: string;
  currency: string;
}

type FieldName = 'sku' | 'name' | 'description' | 'price';

type LoadState = 'loading' | 'failed' | 'ready';

@Component({
  selector: 'app-product-dialog',
  imports: [MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatProgressBarModule, FormField],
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
              <mat-form-field>
                <mat-label>Currency</mat-label>
                <mat-select data-field="currency" [value]="model().currency" (selectionChange)="chooseCurrency($event.value)">
                  @for (currency of currencies(); track currency.code) {
                    <mat-option [value]="currency.code">{{ currency.code }} · {{ currency.name }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
            </div>
          }
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close [disabled]="f().submitting()">Cancel</button>
        <button mat-flat-button type="submit" [disabled]="!ready() || f().invalid() || f().submitting()">{{ editing ? 'Save' : 'Create' }}</button>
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
    .error {
      color: var(--mat-sys-error);
    }
  `,
})
export class ProductDialog {
  private readonly products = inject(ProductsApi);
  private readonly currenciesApi = inject(CurrenciesApi);
  private readonly dialog = inject<MatDialogRef<ProductDialog, string>>(MatDialogRef);
  private readonly data = inject<ProductDialogData>(MAT_DIALOG_DATA);

  protected readonly editing = this.data.id !== null;
  protected readonly load = signal<LoadState>('loading');
  protected readonly currencies = signal<CurrencyItem[]>([]);
  protected readonly model = signal<ProductModel>({ sku: '', name: '', description: '', price: '', currency: '' });
  protected readonly topError = signal<string | null>(null);
  protected readonly ready = computed(() => this.load() === 'ready' && this.model().currency !== '');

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
  });

  constructor() {
    this.start();
  }

  protected start(): void {
    this.load.set('loading');
    const id = this.data.id;
    forkJoin({ currencies: this.currenciesApi.list(), product: id ? this.products.get(id) : of(null) }).subscribe({
      next: ({ currencies, product }) => {
        this.currencies.set(currencies.items);
        if (product) {
          this.model.set({
            sku: product.sku,
            name: product.name,
            description: product.description ?? '',
            price: String(product.price),
            currency: product.currency,
          });
        } else {
          const preferred = currencies.items.find((currency) => currency.isDefault) ?? currencies.items[0];
          this.model.update((model) => ({ ...model, currency: preferred?.code ?? '' }));
        }

        this.load.set('ready');
      },
      error: () => this.load.set('failed'),
    });
  }

  protected chooseCurrency(code: string): void {
    this.model.update((model) => ({ ...model, currency: code }));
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
        if (this.data.id) {
          await firstValueFrom(this.products.update(this.data.id, change));
        } else {
          await firstValueFrom(this.products.create({ sku: value.sku.trim(), ...change }));
        }

        this.dialog.close(value.sku.trim());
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
