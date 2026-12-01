import { Component, effect, inject, signal } from '@angular/core';
import { FormField, ValidationError, form, maxLength, required, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { problemOf } from '../problems';
import { CurrenciesApi } from './currencies-api';

const codePattern = /^[A-Z]{3}$/;
const decimalsPattern = /^[0-4]$/;
const nameMaxLength = 100;
const genericFailure = 'The currency could not be added. Please try again.';

interface NewCurrencyModel {
  code: string;
  name: string;
  minorUnits: string;
}

type FieldName = keyof NewCurrencyModel;

@Component({
  selector: 'app-add-currency-dialog',
  imports: [MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule, FormField],
  template: `
    <h2 mat-dialog-title>Add currency</h2>
    <form novalidate (submit)="onSubmit($event)">
      <mat-dialog-content>
        @if (topError(); as message) {
          <p class="error" role="alert">{{ message }}</p>
        }
        <mat-form-field>
          <mat-label>Code</mat-label>
          <input matInput autocomplete="off" data-field="code" [formField]="f.code" />
          <mat-hint>Three letters, such as CHF</mat-hint>
          @for (error of f.code().errors(); track error.kind + error.message) {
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
          <mat-label>Decimals</mat-label>
          <input matInput inputmode="numeric" autocomplete="off" data-field="minorUnits" [formField]="f.minorUnits" />
          <mat-hint>Digits after the decimal point, 0 to 4</mat-hint>
          @for (error of f.minorUnits().errors(); track error.kind + error.message) {
            <mat-error>{{ error.message }}</mat-error>
          }
        </mat-form-field>
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close [disabled]="f().submitting()">Cancel</button>
        <button mat-flat-button type="submit" [disabled]="f().invalid() || f().submitting()">Add</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    mat-dialog-content {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      min-width: min(24rem, 80vw);
    }
    .error {
      color: var(--mat-sys-error);
    }
  `,
})
export class AddCurrencyDialog {
  private readonly api = inject(CurrenciesApi);
  private readonly dialog = inject<MatDialogRef<AddCurrencyDialog, string>>(MatDialogRef);

  protected readonly model = signal<NewCurrencyModel>({ code: '', name: '', minorUnits: '2' });
  protected readonly topError = signal<string | null>(null);

  protected readonly f = form(this.model, (path) => {
    required(path.code, { message: 'Required.' });
    validate(path.code, ({ value }) => {
      const code = value().trim();
      return code === '' || codePattern.test(code) ? undefined : { kind: 'code', message: 'Use three letters.' };
    });
    required(path.name, { message: 'Required.' });
    maxLength(path.name, nameMaxLength, { message: `At most ${nameMaxLength} characters.` });
    required(path.minorUnits, { message: 'Required.' });
    validate(path.minorUnits, ({ value }) => {
      const decimals = value().trim();
      return decimals === '' || decimalsPattern.test(decimals) ? undefined : { kind: 'decimals', message: 'Use a whole number from 0 to 4.' };
    });
  });

  constructor() {
    effect(() => {
      const code = this.model().code;
      if (code !== code.toUpperCase()) {
        this.model.update((model) => ({ ...model, code: code.toUpperCase() }));
      }
    });
  }

  protected onSubmit(event: Event): void {
    event.preventDefault();
    void this.save();
  }

  private async save(): Promise<void> {
    if (this.f().submitting()) {
      return;
    }

    this.topError.set(null);
    await submit(this.f, async () => {
      const value = this.model();
      const code = value.code.trim();
      try {
        await firstValueFrom(this.api.add({ code, name: value.name.trim(), minorUnits: Number(value.minorUnits.trim()) }));
        this.dialog.close(code);
        return undefined;
      } catch (error) {
        return this.serviceErrors(error);
      }
    });
  }

  private serviceErrors(error: unknown): ValidationError.WithOptionalFieldTree[] {
    const problem = problemOf(error);
    if (problem?.code === 'currency-exists') {
      return [this.fieldError('code', problem.detail ?? 'The tenant already has this currency.')];
    }

    const errors: ValidationError.WithOptionalFieldTree[] = [];
    const unplaced: string[] = [];
    for (const [field, messages] of Object.entries(problem?.errors ?? {})) {
      if (this.isField(field)) {
        errors.push(this.fieldError(field, messages.join(' ')));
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
    return name === 'code' || name === 'name' || name === 'minorUnits';
  }

  private fieldError(field: FieldName, message: string): ValidationError.WithOptionalFieldTree {
    return { kind: 'server', message, fieldTree: this.f[field] };
  }
}
