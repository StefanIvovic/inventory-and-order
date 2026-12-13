import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DataRequest } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';
import { RequestOptions, contextFor } from '../loading/loading.interceptor';
import { productService } from '../products/products-api';

export interface CurrencyItem {
  code: string;
  name: string;
  minorUnits: number;
  isDefault: boolean;
  actions: { canRemove: boolean; canSetDefault: boolean };
}

export interface CurrencyName {
  code: string;
  name: string;
}

export interface CurrencyList {
  items: CurrencyItem[];
  nextCursor: string | null;
  total?: number;
  defaultCurrency: CurrencyName | null;
  actions: { canAdd: boolean };
}

export interface NewCurrency {
  code: string;
  name: string;
  minorUnits: number;
}

@Injectable({ providedIn: 'root' })
export class CurrenciesApi {
  static readonly url = `${productService}/currencies`;
  static readonly defaultUrl = `${productService}/settings/default-currency`;

  private readonly http = inject(HttpClient);

  list(request: DataRequest<object>, options: RequestOptions = {}): Observable<CurrencyList> {
    return this.http.get<CurrencyList>(CurrenciesApi.url, { params: listParams(request), context: contextFor(options) });
  }

  add(currency: NewCurrency): Observable<void> {
    return this.http.post<void>(CurrenciesApi.url, currency);
  }

  remove(code: string): Observable<void> {
    return this.http.delete<void>(`${CurrenciesApi.url}/${encodeURIComponent(code)}`);
  }

  setDefault(code: string): Observable<void> {
    return this.http.put<void>(CurrenciesApi.defaultUrl, { currency: code });
  }
}
