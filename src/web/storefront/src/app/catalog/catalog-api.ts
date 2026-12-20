import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DataRequest, DataSource } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';

export interface CatalogItem {
  id: string;
  sku: string;
  name: string;
  price: number;
  currency: string;
}

export interface CatalogList {
  items: CatalogItem[];
  nextCursor: string | null;
  total?: number;
}

export interface CatalogDetail extends CatalogItem {
  description: string | null;
}

export type CatalogFilters = Record<string, never>;

@Injectable({ providedIn: 'root' })
export class CatalogApi implements DataSource<CatalogFilters, CatalogItem, CatalogList> {
  static readonly url = '/api/product/catalog/products';

  private readonly http = inject(HttpClient);

  load(request: DataRequest<CatalogFilters>): Observable<CatalogList> {
    return this.http.get<CatalogList>(CatalogApi.url, { params: listParams(request) });
  }

  get(id: string): Observable<CatalogDetail> {
    return this.http.get<CatalogDetail>(`${CatalogApi.url}/${encodeURIComponent(id)}`);
  }
}
