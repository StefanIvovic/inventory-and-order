import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { EMPTY, Observable, expand, map, reduce } from 'rxjs';
import { RequestOptions, contextFor } from '../loading/loading.interceptor';

export const inventoryService = '/api/inventory';
const allPageSize = 100;

export interface WarehouseActions {
  canEdit: boolean;
  canDeactivate: boolean;
}

export interface WarehouseItem {
  id: string;
  code: string;
  name: string;
  address: string;
  status: string;
  actions: WarehouseActions;
}

export interface WarehouseList {
  items: WarehouseItem[];
  nextCursor: string | null;
  total?: number;
  actions: { canCreate: boolean };
}

export interface WarehouseInput {
  code: string;
  name: string;
  address: string;
}

export type WarehouseChange = Omit<WarehouseInput, 'code'>;

export interface WarehouseListRequest {
  q: string;
  status: string;
  size: number;
  after: string | null;
  includeTotal: boolean;
}

@Injectable({ providedIn: 'root' })
export class WarehousesApi {
  static readonly url = `${inventoryService}/warehouses`;

  private readonly http = inject(HttpClient);

  list(request: WarehouseListRequest, options: RequestOptions = {}): Observable<WarehouseList> {
    let params = new HttpParams().set('status', request.status).set('size', request.size);
    const q = request.q.trim();
    if (q !== '') {
      params = params.set('q', q);
    }

    if (request.after) {
      params = params.set('after', request.after);
    }

    if (request.includeTotal) {
      params = params.set('includeTotal', true);
    }

    return this.http.get<WarehouseList>(WarehousesApi.url, { params, context: contextFor(options) });
  }

  all(): Observable<WarehouseItem[]> {
    const page = (after: string | null) =>
      this.list({ q: '', status: 'all', size: allPageSize, after, includeTotal: false }, { background: true });
    return page(null).pipe(
      expand((list) => (list.nextCursor ? page(list.nextCursor) : EMPTY)),
      map((list) => list.items),
      reduce((all: WarehouseItem[], items) => [...all, ...items], []),
    );
  }

  get(id: string): Observable<WarehouseItem> {
    return this.http.get<WarehouseItem>(WarehousesApi.warehouseUrl(id));
  }

  create(warehouse: WarehouseInput): Observable<WarehouseItem> {
    return this.http.post<WarehouseItem>(WarehousesApi.url, warehouse);
  }

  update(id: string, change: WarehouseChange): Observable<WarehouseItem> {
    return this.http.put<WarehouseItem>(WarehousesApi.warehouseUrl(id), change);
  }

  deactivate(id: string): Observable<void> {
    return this.http.post<void>(`${WarehousesApi.warehouseUrl(id)}/deactivate`, null);
  }

  private static warehouseUrl(id: string): string {
    return `${WarehousesApi.url}/${encodeURIComponent(id)}`;
  }
}
