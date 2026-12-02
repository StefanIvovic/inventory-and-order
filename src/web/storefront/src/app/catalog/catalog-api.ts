import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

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

export interface CatalogListRequest {
  q: string;
  size: number;
  after: string | null;
  includeTotal: boolean;
}

@Injectable({ providedIn: 'root' })
export class CatalogApi {
  static readonly url = '/api/product/catalog/products';

  private readonly http = inject(HttpClient);

  list(request: CatalogListRequest): Observable<CatalogList> {
    let params = new HttpParams().set('size', request.size);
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

    return this.http.get<CatalogList>(CatalogApi.url, { params });
  }

  get(id: string): Observable<CatalogDetail> {
    return this.http.get<CatalogDetail>(`${CatalogApi.url}/${encodeURIComponent(id)}`);
  }
}
