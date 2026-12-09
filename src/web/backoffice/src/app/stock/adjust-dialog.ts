import { Component, computed, inject, signal } from '@angular/core';
import { FormField, ValidationError, form, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom } from 'rxjs';
import { LookupValue, LookupsApi } from '../lookups/lookups-api';
import { problemOf } from '../problems';
import { inventoryService } from '../warehouses/warehouses-api';
import { IdempotencyKeys } from './idempotency-key';
import { StockApi } from './stock-api';

const reasonList = 'adjustment-reason';
const quantityPattern = /^[+-]?\d+$/;
const quantityMessage = 'Enter a whole number other than zero, negative to remove stock.';
const genericFailure = 'The stock could not be adjusted. Please try again.';

export interface AdjustDialogData {
  productId: string;
  warehouseId: string;
  sku: string;
  productName: string;
  warehouseCode: string;
  onHand: number;
}

export interface AdjustResult {
  sku: string;
  warehouseCode: string;
  quantity: number;
  onHand: number;
}

type LoadState = 'loading' | 'failed' | 'ready';

function parsedQuantity(text: string): number | null {
  const trimmed = text.trim();
  if (!quantityPattern.test(trimmed)) {
    return null;
  }

  const value = Number(trimmed);
  return value !== 0 && Number.isSafeInteger(value) ? value : null;
}

@Component({
  selector: 'app-adjust-dialog',
  imports: [MatDialogModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatButtonModule, MatProgressBarModule, FormField],
  template: `
    <h2 mat-dialog-title>Adjust {{ data.sku }} in {{ data.warehouseCode }}</h2>
    <form novalidate (submit)="onSubmit($event)">
      <mat-dialog-content>
        <p class="product">{{ data.productName }}</p>
        <p>On hand now: {{ count(data.onHand) }}</p>
        @if (topError(); as message) {
          <p class="error" role="alert">{{ message }}</p>
        }
        <mat-form-field>
          <mat-label>Change</mat-label>
          <input matInput inputmode="numeric" autocomplete="off" data-field="quantity" [formField]="f.quantity" />
          <mat-hint>For example -3 to remove three, 5 to add five</mat-hint>
          @for (error of f.quantity().errors(); track error.kind + error.message) {
            <mat-error>{{ error.message }}</mat-error>
          }
        </mat-form-field>
        @if (after(); as text) {
          <p class="after">{{ text }}</p>
        }
        @switch (load()) {
          @case ('loading') {
            <mat-progress-bar mode="indeterminate" aria-label="Loading the reasons" />
          }
          @case ('failed') {
            <p>The reasons could not be loaded.</p>
            <button mat-button type="button" (click)="loadReasons()">Try again</button>
          }
          @case ('ready') {
            <mat-form-field>
              <mat-label>Reason</mat-label>
              <mat-select data-field="reason" [value]="reason()" (selectionChange)="chooseReason($event.value)">
                @for (option of reasons(); track option.code) {
                  <mat-option [value]="option.code">{{ option.name }}</mat-option>
                }
              </mat-select>
            </mat-form-field>
          }
        }
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close [disabled]="f().submitting()">Cancel</button>
        <button mat-flat-button type="submit" [disabled]="!ready() || f().invalid() || f().submitting()">Adjust</button>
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
    .product {
      margin: 0;
      color: var(--mat-sys-on-surface-variant);
    }
    .error {
      color: var(--mat-sys-error);
    }
  `,
})
export class AdjustDialog {
  private readonly stock = inject(StockApi);
  private readonly lookups = inject(LookupsApi);
  private readonly dialog = inject<MatDialogRef<AdjustDialog, AdjustResult>>(MatDialogRef);
  protected readonly data = inject<AdjustDialogData>(MAT_DIALOG_DATA);

  protected readonly load = signal<LoadState>('loading');
  protected readonly reasons = signal<LookupValue[]>([]);
  protected readonly reason = signal<string | null>(null);
  protected readonly model = signal({ quantity: '' });
  protected readonly topError = signal<string | null>(null);
  protected readonly ready = computed(() => this.load() === 'ready' && this.reason() !== null);

  protected readonly after = computed(() => {
    const quantity = parsedQuantity(this.model().quantity);
    return quantity === null ? null : `On hand after: ${this.count(this.data.onHand + quantity)}`;
  });

  protected readonly f = form(this.model, (path) => {
    validate(path.quantity, ({ value }) => (parsedQuantity(value()) === null ? { kind: 'quantity', message: quantityMessage } : undefined));
  });

  private readonly keys = new IdempotencyKeys();

  constructor() {
    this.loadReasons();
  }

  protected loadReasons(): void {
    this.load.set('loading');
    this.lookups.values(reasonList, { background: true }, inventoryService).subscribe({
      next: (values) => {
        this.reasons.set(values);
        this.load.set('ready');
      },
      error: () => this.load.set('failed'),
    });
  }

  protected chooseReason(code: string): void {
    this.reason.set(code);
  }

  protected count(value: number): string {
    return value.toLocaleString('en-US');
  }

  protected onSubmit(event: Event): void {
    event.preventDefault();
    void this.save();
  }

  private async save(): Promise<void> {
    const reason = this.reason();
    const quantity = parsedQuantity(this.model().quantity);
    if (this.f().submitting() || reason === null || quantity === null) {
      return;
    }

    this.topError.set(null);
    await submit(this.f, async () => {
      const adjustment = { productId: this.data.productId, warehouseId: this.data.warehouseId, quantity, reason };
      try {
        const answer = await firstValueFrom(this.stock.adjust(adjustment, this.keys.keyFor(adjustment)));
        this.dialog.close({ sku: this.data.sku, warehouseCode: this.data.warehouseCode, quantity, onHand: answer.onHand });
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
