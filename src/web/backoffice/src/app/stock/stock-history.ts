import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { catchError, of } from 'rxjs';
import { DataColumn, DataFilters } from '../data-table/column';
import { DataSource } from '../data-table/data-source';
import { DataTable } from '../data-table/data-table';
import { LookupSelect, LookupSelectValue } from '../lookups/lookup-select';
import { LookupValue, LookupsApi } from '../lookups/lookups-api';
import { inventoryService } from '../warehouses/warehouses-api';
import { StockApi, StockEntry, StockEntryFilters, StockEntryPage } from './stock-api';

const kindList = 'stock-entry-kind';
const reasonList = 'adjustment-reason';
const noFilters: StockEntryFilters = { kind: null, reason: null };

export interface StockHistoryData {
  productId: string;
  warehouseId: string;
  sku: string;
  productName: string;
  warehouseCode: string;
}

@Component({
  selector: 'app-stock-history',
  imports: [MatDialogModule, MatButtonModule, DatePipe, LookupSelect, DataTable, DataColumn, DataFilters],
  template: `
    <h2 mat-dialog-title>History of {{ data.sku }} in {{ data.warehouseCode }}</h2>
    <mat-dialog-content>
      <p class="product">{{ data.productName }}</p>
      <app-data-table
        appearance="dialog"
        [source]="source"
        noun="entries"
        searchLabel="Search email"
        [searchMaxLength]="256"
        noneText="No entries yet."
        loadingLabel="Loading the history"
        noAccessMessage="You don't have access to stock history."
        errorMessage="The history could not be loaded."
        [(filters)]="filters"
        [defaults]="noFilters"
      >
        <ng-container appFilters>
          <app-lookup-select
            data-filter="kind"
            [typeCode]="kindList"
            label="Change"
            emptyLabel="All"
            [service]="service"
            [value]="filters().kind"
            (valueChange)="filter({ kind: single($event) })"
          />
          <app-lookup-select
            data-filter="reason"
            [typeCode]="reasonList"
            label="Reason"
            emptyLabel="All"
            [service]="service"
            [value]="filters().reason"
            (valueChange)="filter({ reason: single($event) })"
          />
        </ng-container>
        <ng-template appColumn="at" header="When" let-entry>{{ entry.at | date: 'medium' }}</ng-template>
        <ng-template appColumn="kind" header="Change" let-entry>{{ nameOf(kinds(), entry.kind) }}</ng-template>
        <ng-template appColumn="quantity" header="Quantity" let-entry><span class="number">{{ signed(entry.quantity) }}</span></ng-template>
        <ng-template appColumn="reason" header="Reason" let-entry>{{ nameOf(reasons(), entry.reason) }}</ng-template>
        <ng-template appColumn="onHandAfter" header="On hand after" let-entry><span class="number">{{ count(entry.onHandAfter) }}</span></ng-template>
        <ng-template appColumn="user" header="By" let-entry>{{ entry.userEmail ?? 'Unknown' }}</ng-template>
      </app-data-table>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Close</button>
    </mat-dialog-actions>
  `,
  styles: `
    .product {
      margin-top: 0;
      color: var(--mat-sys-on-surface-variant);
    }
    .number {
      font-variant-numeric: tabular-nums;
    }
  `,
})
export class StockHistory {
  private readonly api = inject(StockApi);
  private readonly lookups = inject(LookupsApi);
  protected readonly data = inject<StockHistoryData>(MAT_DIALOG_DATA);

  protected readonly service = inventoryService;
  protected readonly kindList = kindList;
  protected readonly reasonList = reasonList;
  protected readonly noFilters = noFilters;
  protected readonly filters = signal(noFilters);
  protected readonly kinds = this.names(kindList);
  protected readonly reasons = this.names(reasonList);
  protected readonly source: DataSource<StockEntryFilters, StockEntry, StockEntryPage> = {
    load: (request, options) => this.api.entries(this.data.productId, this.data.warehouseId, request, options),
  };

  protected single(value: LookupSelectValue): string | null {
    return typeof value === 'string' ? value : null;
  }

  protected filter(change: Partial<StockEntryFilters>): void {
    this.filters.update((filters) => ({ ...filters, ...change }));
  }

  protected nameOf(values: LookupValue[], code: string | undefined): string {
    return code === undefined ? '' : (values.find((value) => value.code === code)?.name ?? '');
  }

  protected signed(value: number): string {
    return value > 0 ? `+${this.count(value)}` : this.count(value);
  }

  protected count(value: number): string {
    return value.toLocaleString('en-US');
  }

  private names(typeCode: string) {
    return toSignal(this.lookups.values(typeCode, { background: true }, inventoryService).pipe(catchError(() => of<LookupValue[]>([]))), {
      initialValue: [],
    });
  }
}
