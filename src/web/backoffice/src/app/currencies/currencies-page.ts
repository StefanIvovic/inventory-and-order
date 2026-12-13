import { Component, inject, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Observable } from 'rxjs';
import { ConfirmData, ConfirmDialog } from '../confirm-dialog';
import { DataActions, DataColumn } from '../data-table/column';
import { DataSource } from '../data-table/data-source';
import { DataTable } from '../data-table/data-table';
import { PageHeader } from '../layout/page-header';
import { messageOf } from '../problems';
import { SessionService } from '../session/session.service';
import { AddCurrencyDialog } from './add-currency-dialog';
import { CurrenciesApi, CurrencyItem, CurrencyList } from './currencies-api';

const changeFailed = 'The currency could not be changed. Please try again.';
const snackDuration = 5000;

@Component({
  selector: 'app-currencies-page',
  imports: [MatButtonModule, MatIconModule, PageHeader, DataTable, DataColumn, DataActions],
  template: `
    @if (!available) {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Currencies">
        @if (canAdd()) {
          <button matButton="filled" type="button" (click)="add()"><mat-icon>add</mat-icon>Add currency</button>
        }
      </app-page-header>
      <app-data-table [source]="source" noun="currencies" searchLabel="Search code or name" searchButtonLabel="Search currencies" [searchMaxLength]="100">
        <ng-template appColumn="code" header="Code" let-currency>{{ currency.code }}</ng-template>
        <ng-template appColumn="name" header="Name" let-currency>{{ currency.name }}</ng-template>
        <ng-template appColumn="decimals" header="Decimals" let-currency>{{ currency.minorUnits }}</ng-template>
        <ng-template appColumn="default" header="Default" let-currency>{{ currency.isDefault ? 'Default' : '' }}</ng-template>
        <ng-template appActions let-currency>
          @if (currency.actions.canSetDefault) {
            <button matButton type="button" (click)="makeDefault(currency)"><mat-icon>star</mat-icon>Make default</button>
          }
          @if (currency.actions.canRemove) {
            <button matButton class="danger" type="button" (click)="remove(currency)"><mat-icon>delete</mat-icon>Remove</button>
          }
        </ng-template>
      </app-data-table>
    }
  `,
})
export class CurrenciesPage {
  private readonly api = inject(CurrenciesApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly table = viewChild<DataTable<object, CurrencyItem, CurrencyList>>(DataTable);
  private readonly session = inject(SessionService).state();

  protected readonly available = this.session.kind === 'signed-in' && this.session.user.userType !== 'platform';
  protected readonly source: DataSource<object, CurrencyItem, CurrencyList> = { load: (request, options) => this.api.list(request, options) };

  protected canAdd(): boolean {
    const table = this.table();
    return (table?.state() === 'loaded' || table?.state() === 'empty') && table.current()?.actions.canAdd === true;
  }

  protected add(): void {
    this.dialog
      .open<AddCurrencyDialog, unknown, string>(AddCurrencyDialog)
      .afterClosed()
      .subscribe((code) => {
        if (code) {
          this.snackBar.open(`${code} added.`, undefined, { duration: snackDuration });
          this.table()?.restart();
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
          destructive: true,
          confirm: 'Remove',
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
        this.table()?.restart();
      },
      error: (error: unknown) => {
        this.snackBar.open(messageOf(error, changeFailed), undefined, { duration: snackDuration });
        this.table()?.restart();
      },
    });
  }
}
