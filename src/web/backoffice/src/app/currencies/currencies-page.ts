import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatDialog } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { Observable } from 'rxjs';
import { PageHeader } from '../layout/page-header';
import { ConfirmData, ConfirmDialog } from '../confirm-dialog';
import { messageOf, problemOf } from '../problems';
import { SessionService } from '../session/session.service';
import { AddCurrencyDialog } from './add-currency-dialog';
import { CurrenciesApi, CurrencyItem, CurrencyList } from './currencies-api';

const changeFailed = 'The currency could not be changed. Please try again.';
const snackDuration = 5000;

type PageState = { kind: 'not-available' } | { kind: 'loading' } | { kind: 'no-access' } | { kind: 'error' } | { kind: 'loaded' };

@Component({
  selector: 'app-currencies-page',
  imports: [MatTableModule, MatButtonModule, MatCardModule, MatIconModule, PageHeader, MatProgressBarModule],
  template: `
    @if (state().kind === 'not-available') {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Currencies">
        @if (state().kind === 'loaded' && list()?.actions?.canAdd) {
          <button matButton="filled" type="button" (click)="add()"><mat-icon>add</mat-icon>Add currency</button>
        }
      </app-page-header>
      @switch (state().kind) {
        @case ('loading') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <mat-progress-bar mode="indeterminate" aria-label="Loading currencies" />
            </div>
          </mat-card>
        }
        @case ('no-access') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>You don't have access to currencies.</p>
            </div>
          </mat-card>
        }
        @case ('error') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>Currencies could not be loaded.</p>
              <button matButton="outlined" type="button" (click)="start()"><mat-icon>refresh</mat-icon>Try again</button>
            </div>
          </mat-card>
        }
        @case ('loaded') {
          <mat-card appearance="outlined" class="list-card">
            <table mat-table [dataSource]="list()?.items ?? []">
              <ng-container matColumnDef="code">
                <th mat-header-cell *matHeaderCellDef>Code</th>
                <td mat-cell *matCellDef="let currency">{{ currency.code }}</td>
              </ng-container>
              <ng-container matColumnDef="name">
                <th mat-header-cell *matHeaderCellDef>Name</th>
                <td mat-cell *matCellDef="let currency">{{ currency.name }}</td>
              </ng-container>
              <ng-container matColumnDef="decimals">
                <th mat-header-cell *matHeaderCellDef>Decimals</th>
                <td mat-cell *matCellDef="let currency">{{ currency.minorUnits }}</td>
              </ng-container>
              <ng-container matColumnDef="default">
                <th mat-header-cell *matHeaderCellDef>Default</th>
                <td mat-cell *matCellDef="let currency">{{ currency.isDefault ? 'Default' : '' }}</td>
              </ng-container>
              <ng-container matColumnDef="actions">
                <th mat-header-cell *matHeaderCellDef>Actions</th>
                <td mat-cell *matCellDef="let currency">
                  @if (currency.actions.canSetDefault) {
                    <button matButton type="button" (click)="makeDefault(currency)"><mat-icon>star</mat-icon>Make default</button>
                  }
                  @if (currency.actions.canRemove) {
                    <button matButton class="danger" type="button" (click)="remove(currency)"><mat-icon>delete</mat-icon>Remove</button>
                  }
                </td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr>
              <tr mat-row *matRowDef="let row; columns: columns"></tr>
            </table>
          </mat-card>
        }
      }
    }
  `,
})
export class CurrenciesPage {
  private readonly api = inject(CurrenciesApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly session = inject(SessionService);

  protected readonly columns = ['code', 'name', 'decimals', 'default', 'actions'];
  protected readonly state = signal<PageState>({ kind: 'loading' });
  protected readonly list = signal<CurrencyList | null>(null);

  private generation = 0;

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
    this.reload();
  }

  protected add(): void {
    this.dialog
      .open<AddCurrencyDialog, unknown, string>(AddCurrencyDialog)
      .afterClosed()
      .subscribe((code) => {
        if (code) {
          this.snackBar.open(`${code} added.`, undefined, { duration: snackDuration });
          this.reload();
        }
      });
  }

  protected makeDefault(currency: CurrencyItem): void {
    this.change(this.api.setDefault(currency.code), `${currency.code} is now the default currency.`);
  }

  protected remove(currency: CurrencyItem): void {
    this.dialog
      .open<ConfirmDialog, ConfirmData, boolean>(ConfirmDialog, {
        data: {
          title: 'Remove currency',
          text: `Remove ${currency.code} (${currency.name}) from the currencies products can use?`,
          destructive: true, confirm: 'Remove',
        },
      })
      .afterClosed()
      .subscribe((confirmed) => {
        if (confirmed) {
          this.change(this.api.remove(currency.code), `${currency.code} removed.`);
        }
      });
  }

  private change(action: Observable<void>, done: string): void {
    action.subscribe({
      next: () => {
        this.snackBar.open(done, undefined, { duration: snackDuration });
        this.reload();
      },
      error: (error: unknown) => {
        this.snackBar.open(messageOf(error, changeFailed), undefined, { duration: snackDuration });
        this.reload();
      },
    });
  }

  private reload(): void {
    const generation = ++this.generation;
    this.api.list().subscribe({
      next: (list) => {
        if (generation === this.generation) {
          this.list.set(list);
          this.state.set({ kind: 'loaded' });
        }
      },
      error: (error: unknown) => {
        if (generation === this.generation) {
          this.state.set({ kind: problemOf(error)?.status === 403 ? 'no-access' : 'error' });
        }
      },
    });
  }
}
