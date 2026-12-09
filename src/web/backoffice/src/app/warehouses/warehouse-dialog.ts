import { Component, computed, inject, signal } from '@angular/core';
import { FormField, ValidationError, form, maxLength, readonly, submit, validate } from '@angular/forms/signals';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { firstValueFrom } from 'rxjs';
import { problemOf } from '../problems';
import { WarehousesApi } from './warehouses-api';

const codePattern = /^[A-Za-z0-9._-]{1,32}$/;
const nameMaxLength = 200;
const addressMaxLength = 500;
const genericFailure = 'The warehouse could not be saved. Please try again.';

export interface WarehouseDialogData {
  id: string | null;
}

interface WarehouseModel {
  code: string;
  name: string;
  address: string;
}

type FieldName = keyof WarehouseModel;

type LoadState = 'loading' | 'failed' | 'ready';

@Component({
  selector: 'app-warehouse-dialog',
  imports: [MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatProgressBarModule, FormField],
  template: `
    <h2 mat-dialog-title>{{ editing ? 'Edit warehouse' : 'Create warehouse' }}</h2>
    <form novalidate (submit)="onSubmit($event)">
      <mat-dialog-content>
        @switch (load()) {
          @case ('loading') {
            <mat-progress-bar mode="indeterminate" aria-label="Loading the warehouse" />
          }
          @case ('failed') {
            <p>The warehouse could not be loaded.</p>
            <button mat-button type="button" (click)="start()">Try again</button>
          }
          @case ('ready') {
            @if (topError(); as message) {
              <p class="error" role="alert">{{ message }}</p>
            }
            <mat-form-field>
              <mat-label>Code</mat-label>
              <input matInput autocomplete="off" data-field="code" [formField]="f.code" />
              @if (!editing) {
                <mat-hint>Up to 32 letters, digits, dots, hyphens or underscores; fixed once created</mat-hint>
              }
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
              <mat-label>Address</mat-label>
              <textarea matInput rows="3" data-field="address" [formField]="f.address"></textarea>
              @for (error of f.address().errors(); track error.kind + error.message) {
                <mat-error>{{ error.message }}</mat-error>
              }
            </mat-form-field>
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
    .error {
      color: var(--mat-sys-error);
    }
  `,
})
export class WarehouseDialog {
  private readonly warehouses = inject(WarehousesApi);
  private readonly dialog = inject<MatDialogRef<WarehouseDialog, string>>(MatDialogRef);
  private readonly data = inject<WarehouseDialogData>(MAT_DIALOG_DATA);

  protected readonly editing = this.data.id !== null;
  protected readonly load = signal<LoadState>(this.editing ? 'loading' : 'ready');
  protected readonly model = signal<WarehouseModel>({ code: '', name: '', address: '' });
  protected readonly topError = signal<string | null>(null);
  protected readonly ready = computed(() => this.load() === 'ready');

  protected readonly f = form(this.model, (path) => {
    readonly(path.code, { when: () => this.editing });
    validate(path.code, ({ value }) => {
      const code = value().trim();
      if (code === '') {
        return { kind: 'required', message: 'Required.' };
      }

      return codePattern.test(code) ? undefined : { kind: 'code', message: 'Use 1–32 letters, digits, dots, hyphens or underscores.' };
    });
    validate(path.name, ({ value }) => (value().trim() === '' ? { kind: 'required', message: 'Required.' } : undefined));
    maxLength(path.name, nameMaxLength, { message: `At most ${nameMaxLength} characters.` });
    validate(path.address, ({ value }) => (value().trim() === '' ? { kind: 'required', message: 'Required.' } : undefined));
    maxLength(path.address, addressMaxLength, { message: `At most ${addressMaxLength} characters.` });
  });

  constructor() {
    if (this.editing) {
      this.start();
    }
  }

  protected start(): void {
    const id = this.data.id;
    if (!id) {
      return;
    }

    this.load.set('loading');
    this.warehouses.get(id).subscribe({
      next: (warehouse) => {
        this.model.set({ code: warehouse.code, name: warehouse.name, address: warehouse.address });
        this.load.set('ready');
      },
      error: () => this.load.set('failed'),
    });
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
      const code = value.code.trim();
      const change = { name: value.name.trim(), address: value.address.trim() };
      try {
        if (this.data.id) {
          await firstValueFrom(this.warehouses.update(this.data.id, change));
        } else {
          await firstValueFrom(this.warehouses.create({ code, ...change }));
        }

        this.dialog.close(code);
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
    return name === 'code' || name === 'name' || name === 'address';
  }
}
