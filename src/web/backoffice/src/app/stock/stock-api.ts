import { HttpClient, HttpParams } from '@angular/common/http';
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
}
