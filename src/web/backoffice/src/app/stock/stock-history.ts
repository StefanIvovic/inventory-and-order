import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { LookupValue, LookupsApi } from '../lookups/lookups-api';
import { problemOf } from '../problems';
import { inventoryService } from '../warehouses/warehouses-api';
import { StockApi, StockEntry } from './stock-api';

const pageSize = 25;
const kindList = 'stock-entry-kind';
const reasonList = 'adjustment-reason';

export interface StockHistoryData {
  productId: string;
  warehouseId: string;
  sku: string;
  productName: string;
  warehouseCode: string;
}

type LoadState = 'loading' | 'no-access' | 'failed' | 'ready';

@Component({
  selector: 'app-stock-history',
  imports: [MatDialogModule, MatButtonModule, MatProgressBarModule, MatTableModule, DatePipe],
  template: `
    <h2 mat-dialog-title>History of {{ data.sku }} in {{ data.warehouseCode }}</h2>
    <mat-dialog-content>
      <p class="product">{{ data.productName }}</p>
      @switch (load()) {
        @case ('loading') {
          <mat-progress-bar mode="indeterminate" aria-label="Loading the history" />
        }
        @case ('no-access') {
          <p>You don't have access to stock history.</p>
        }
        @case ('failed') {
          <p>The history could not be loaded.</p>
          <button mat-button type="button" (click)="start()">Try again</button>
        }
        @case ('ready') {
          @if (entries().length === 0) {
            <p>No entries yet.</p>
          } @else {
            <table mat-table [dataSource]="entries()">
              <ng-container matColumnDef="at">
                <th mat-header-cell *matHeaderCellDef>When</th>
                <td mat-cell *matCellDef="let entry">{{ entry.at | date: 'medium' }}</td>
              </ng-container>
              <ng-container matColumnDef="kind">
                <th mat-header-cell *matHeaderCellDef>Change</th>
                <td mat-cell *matCellDef="let entry">{{ nameOf(kinds(), entry.kind) }}</td>
              </ng-container>
              <ng-container matColumnDef="quantity">
                <th mat-header-cell *matHeaderCellDef>Quantity</th>
                <td mat-cell *matCellDef="let entry" class="number">{{ signed(entry.quantity) }}</td>
              </ng-container>
              <ng-container matColumnDef="reason">
                <th mat-header-cell *matHeaderCellDef>Reason</th>
                <td mat-cell *matCellDef="let entry">{{ nameOf(reasons(), entry.reason) }}</td>
              </ng-container>
              <ng-container matColumnDef="onHandAfter">
                <th mat-header-cell *matHeaderCellDef>On hand after</th>
                <td mat-cell *matCellDef="let entry" class="number">{{ count(entry.onHandAfter) }}</td>
              </ng-container>
              <ng-container matColumnDef="user">
                <th mat-header-cell *matHeaderCellDef>By</th>
                <td mat-cell *matCellDef="let entry">{{ entry.userEmail ?? 'Unknown' }}</td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr>
              <tr mat-row *matRowDef="let row; columns: columns"></tr>
            </table>
          }
          @if (moreFailed()) {
            <p>More entries could not be loaded.</p>
            <button mat-button type="button" (click)="more()">Try again</button>
          } @else if (nextCursor()) {
            <button mat-button type="button" [disabled]="fetching()" (click)="more()">Show more</button>
          }
        }
      }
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
    table {
      width: 100%;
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

  protected readonly columns = ['at', 'kind', 'quantity', 'reason', 'onHandAfter', 'user'];
  protected readonly load = signal<LoadState>('loading');
  protected readonly entries = signal<StockEntry[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly fetching = signal(false);
  protected readonly moreFailed = signal(false);
  protected readonly kinds = signal<LookupValue[]>([]);
  protected readonly reasons = signal<LookupValue[]>([]);

  constructor() {
    this.lookups.values(kindList, { background: true }, inventoryService).subscribe({
      next: (values) => this.kinds.set(values),
      error: () => this.kinds.set([]),
    });
    this.lookups.values(reasonList, { background: true }, inventoryService).subscribe({
      next: (values) => this.reasons.set(values),
      error: () => this.reasons.set([]),
    });
    this.start();
  }

  protected start(): void {
    this.load.set('loading');
    this.api.entries(this.data.productId, this.data.warehouseId, { size: pageSize, after: null }).subscribe({
      next: (page) => {
        this.entries.set(page.items);
        this.nextCursor.set(page.nextCursor);
        this.load.set('ready');
      },
      error: (error: unknown) => this.load.set(problemOf(error)?.status === 403 ? 'no-access' : 'failed'),
    });
  }

  protected more(): void {
    const after = this.nextCursor();
    if (!after || this.fetching()) {
      return;
    }

    this.fetching.set(true);
    this.moreFailed.set(false);
    this.api.entries(this.data.productId, this.data.warehouseId, { size: pageSize, after }).subscribe({
      next: (page) => {
        this.fetching.set(false);
        this.entries.update((shown) => [...shown, ...page.items]);
        this.nextCursor.set(page.nextCursor);
      },
      error: () => {
        this.fetching.set(false);
        this.moreFailed.set(true);
      },
    });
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
}
