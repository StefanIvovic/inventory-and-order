import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { BACKGROUND } from '../loading/loading.interceptor';
import { CurrenciesApi, CurrencyList } from './currencies-api';

describe('CurrenciesApi', () => {
  let http: HttpTestingController;
  let api: CurrenciesApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(CurrenciesApi);
  });

  afterEach(() => http.verify());

  it('lists a page of the tenant currencies', async () => {
    const list: CurrencyList = {
      items: [{ code: 'EUR', name: 'Euro', minorUnits: 2, isDefault: true, actions: { canRemove: false, canSetDefault: false } }],
      nextCursor: null,
      total: 1,
      defaultCurrency: { code: 'EUR', name: 'Euro' },
      actions: { canAdd: true },
    };
    const answer = firstValueFrom(api.list({ q: '', filters: {}, size: 25, after: null, includeTotal: true }));

    const request = http.expectOne((candidate) => candidate.url === '/api/product/currencies');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['size', 'includeTotal']);
    request.flush(list);

    expect(await answer).toEqual(list);
  });

  it('searches and pages the currencies, in the background when asked', () => {
    api.list({ q: ' eu ', filters: {}, size: 10, after: 'c1', includeTotal: false }, { background: true }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/product/currencies');
    expect(Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]))).toEqual({ size: '10', q: 'eu', after: 'c1' });
    expect(request.request.context.get(BACKGROUND)).toBe(true);
    request.flush({ items: [], nextCursor: null, defaultCurrency: null, actions: { canAdd: false } });
  });

  it('adds a currency', () => {
    const body = { code: 'CHF', name: 'Swiss franc', minorUnits: 2 };
    api.add(body).subscribe();

    const request = http.expectOne('/api/product/currencies');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush(null, { status: 201, statusText: 'Created' });
  });

  it('removes a currency', () => {
    api.remove('USD').subscribe();

    const request = http.expectOne('/api/product/currencies/USD');
    expect(request.request.method).toBe('DELETE');
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('sets the default currency', () => {
    api.setDefault('CHF').subscribe();

    const request = http.expectOne('/api/product/settings/default-currency');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ currency: 'CHF' });
    request.flush(null, { status: 204, statusText: 'No Content' });
  });
});
