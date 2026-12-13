import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DataRequest } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';
import { RequestOptions, contextFor } from '../loading/loading.interceptor';

export const productService = '/api/product';

export interface ProductActions {
  canEdit: boolean;
  canArchive: boolean;
  canRestore: boolean;
}

export interface ProductItem {
  id: string;
  sku: string;
  name: string;
  price: number;
  currency: string;
  status: string;
  actions: ProductActions;
}

export interface ProductList {
  items: ProductItem[];
  nextCursor: string | null;
  total?: number;
  actions: { canCreate: boolean };
}

export interface ProductDetail extends ProductItem {
  description: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface ProductFilters {
  status: string;
}

export interface ProductInput {
  sku: string;
  name: string;
  description: string | null;
  price: number;
  currency: string;
}

export type ProductChange = Omit<ProductInput, 'sku'>;

@Injectable({ providedIn: 'root' })
export class ProductsApi {
  static readonly url = `${productService}/products`;

  private readonly http = inject(HttpClient);

  list(request: DataRequest<ProductFilters>, options: RequestOptions = {}): Observable<ProductList> {
    return this.http.get<ProductList>(ProductsApi.url, { params: listParams(request), context: contextFor(options) });
  }

  get(id: string): Observable<ProductDetail> {
    return this.http.get<ProductDetail>(ProductsApi.productUrl(id));
  }

  create(product: ProductInput): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(ProductsApi.url, product);
  }

  update(id: string, change: ProductChange): Observable<void> {
    return this.http.put<void>(ProductsApi.productUrl(id), change);
  }

  archive(id: string): Observable<void> {
    return this.http.post<void>(`${ProductsApi.productUrl(id)}/archive`, null);
  }

  restore(id: string): Observable<void> {
    return this.http.post<void>(`${ProductsApi.productUrl(id)}/restore`, null);
  }

  private static productUrl(id: string): string {
    return `${ProductsApi.url}/${encodeURIComponent(id)}`;
  }
}
