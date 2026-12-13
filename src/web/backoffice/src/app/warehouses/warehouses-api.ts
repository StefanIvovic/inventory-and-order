import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { EMPTY, Observable, expand, map, reduce } from 'rxjs';
import { DataRequest } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';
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

export interface WarehouseFilters {
  status: string;
}

@Injectable({ providedIn: 'root' })
export class WarehousesApi {
  static readonly url = `${inventoryService}/warehouses`;

  private readonly http = inject(HttpClient);

  list(request: DataRequest<WarehouseFilters>, options: RequestOptions = {}): Observable<WarehouseList> {
    return this.http.get<WarehouseList>(WarehousesApi.url, { params: listParams(request), context: contextFor(options) });
  }

  all(): Observable<WarehouseItem[]> {
    const page = (after: string | null) =>
      this.list({ q: '', filters: { status: 'all' }, size: allPageSize, after, includeTotal: false }, { background: true });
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
