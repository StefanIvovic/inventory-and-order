import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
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
}

export interface StockEntryRequest {
  size: number;
  after: string | null;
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

export interface StockListRequest {
  q: string;
  warehouseId: string | null;
  size: number;
  after: string | null;
  includeTotal: boolean;
}

@Injectable({ providedIn: 'root' })
export class StockApi {
  static readonly url = `${inventoryService}/stock`;

  private readonly http = inject(HttpClient);

  list(request: StockListRequest, options: RequestOptions = {}): Observable<StockList> {
    let params = new HttpParams().set('size', request.size);
    const q = request.q.trim();
    if (q !== '') {
      params = params.set('q', q);
    }

    if (request.warehouseId) {
      params = params.set('warehouseId', request.warehouseId);
    }

    if (request.after) {
      params = params.set('after', request.after);
    }

    if (request.includeTotal) {
      params = params.set('includeTotal', true);
    }

    return this.http.get<StockList>(StockApi.url, { params, context: contextFor(options) });
  }

  receive(receipt: StockReceipt, idempotencyKey: string): Observable<StockChangeAnswer> {
    return this.http.post<StockChangeAnswer>(`${StockApi.url}/receipts`, receipt, { headers: StockApi.keyed(idempotencyKey) });
  }

  adjust(adjustment: StockAdjustment, idempotencyKey: string): Observable<StockChangeAnswer> {
    return this.http.post<StockChangeAnswer>(`${StockApi.url}/adjustments`, adjustment, { headers: StockApi.keyed(idempotencyKey) });
  }

  entries(productId: string, warehouseId: string, request: StockEntryRequest): Observable<StockEntryPage> {
    let params = new HttpParams().set('size', request.size);
    if (request.after) {
      params = params.set('after', request.after);
    }

    const url = `${StockApi.url}/${encodeURIComponent(productId)}/${encodeURIComponent(warehouseId)}/entries`;
    return this.http.get<StockEntryPage>(url, { params });
  }

  private static keyed(idempotencyKey: string): HttpHeaders {
    return new HttpHeaders({ 'Idempotency-Key': idempotencyKey });
  }
}
