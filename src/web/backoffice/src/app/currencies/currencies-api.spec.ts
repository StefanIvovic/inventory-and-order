import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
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

  it('lists the tenant currencies', async () => {
    const list: CurrencyList = {
      items: [{ code: 'EUR', name: 'Euro', minorUnits: 2, isDefault: true, actions: { canRemove: false, canSetDefault: false } }],
      actions: { canAdd: true },
    };
    const answer = firstValueFrom(api.list());

    const request = http.expectOne('/api/product/currencies');
    expect(request.request.method).toBe('GET');
    request.flush(list);

    expect(await answer).toEqual(list);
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
