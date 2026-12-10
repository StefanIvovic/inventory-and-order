import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { inventoryService } from '../warehouses/warehouses-api';

export interface ProductMatch {
  id: string;
  sku: string;
  name: string;
}

export interface ProductMatchList {
  items: ProductMatch[];
  nextCursor: string | null;
}

export interface ProductSearchRequest {
  q: string;
  size: number;
  after: string | null;
}

@Injectable({ providedIn: 'root' })
export class ProductSearchApi {
  static readonly url = `${inventoryService}/products`;

  private readonly http = inject(HttpClient);

  search(request: ProductSearchRequest): Observable<ProductMatchList> {
    let params = new HttpParams().set('size', request.size);
    const q = request.q.trim();
    if (q !== '') {
      params = params.set('q', q);
    }

    if (request.after) {
      params = params.set('after', request.after);
    }

    return this.http.get<ProductMatchList>(ProductSearchApi.url, { params });
  }
}
