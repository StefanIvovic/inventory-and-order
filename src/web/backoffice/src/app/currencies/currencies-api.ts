import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { productService } from '../products/products-api';

export interface CurrencyItem {
  code: string;
  name: string;
  minorUnits: number;
  isDefault: boolean;
  actions: { canRemove: boolean; canSetDefault: boolean };
}

export interface CurrencyList {
  items: CurrencyItem[];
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

  list(): Observable<CurrencyList> {
    return this.http.get<CurrencyList>(CurrenciesApi.url);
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
