import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DataRequest } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';
import { RequestOptions, contextFor } from '../loading/loading.interceptor';
import { inventoryService } from '../warehouses/warehouses-api';

export interface StockItem {
  productId: string;
  sku: string;
  productName: string;
  warehouseId: string;
  warehouseCode: string;
  onHand: number;
  actions: { canAdjust: boolean };
}

export interface StockList {
  items: StockItem[];
  nextCursor: string | null;
  total?: number;
  actions: { canReceive: boolean };
}

export interface StockEntry {
  id: string;
  at: string;
  kind: string;
  quantity: number;
  reason?: string;
  onHandAfter: number;
  userEmail: string | null;
}

export interface StockEntryPage {
  items: StockEntry[];
  nextCursor: string | null;
  total?: number;
}

export interface StockEntryFilters {
  kind: string | null;
  reason: string | null;
}

export interface StockReceipt {
  productId: string;
  warehouseId: string;
  quantity: number;
}

export interface StockAdjustment {
  productId: string;
  warehouseId: string;
  quantity: number;
  reason: string;
}

export interface StockChangeAnswer {
  entryId: string;
  onHand: number;
}

export interface StockFilters {
  warehouseId: string | null;
}

@Injectable({ providedIn: 'root' })
export class StockApi {
  static readonly url = `${inventoryService}/stock`;

  private readonly http = inject(HttpClient);

  list(request: DataRequest<StockFilters>, options: RequestOptions = {}): Observable<StockList> {
    return this.http.get<StockList>(StockApi.url, { params: listParams(request), context: contextFor(options) });
  }

  receive(receipt: StockReceipt, idempotencyKey: string): Observable<StockChangeAnswer> {
    return this.http.post<StockChangeAnswer>(`${StockApi.url}/receipts`, receipt, { headers: StockApi.keyed(idempotencyKey) });
  }

  adjust(adjustment: StockAdjustment, idempotencyKey: string): Observable<StockChangeAnswer> {
    return this.http.post<StockChangeAnswer>(`${StockApi.url}/adjustments`, adjustment, { headers: StockApi.keyed(idempotencyKey) });
  }

  entries(productId: string, warehouseId: string, request: DataRequest<StockEntryFilters>, options: RequestOptions = {}): Observable<StockEntryPage> {
    const url = `${StockApi.url}/${encodeURIComponent(productId)}/${encodeURIComponent(warehouseId)}/entries`;
    return this.http.get<StockEntryPage>(url, { params: listParams(request), context: contextFor(options) });
  }

  private static keyed(idempotencyKey: string): HttpHeaders {
    return new HttpHeaders({ 'Idempotency-Key': idempotencyKey });
  }
}
