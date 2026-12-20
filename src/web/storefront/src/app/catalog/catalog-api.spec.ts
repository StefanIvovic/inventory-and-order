import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { CatalogApi, CatalogDetail, CatalogList } from './catalog-api';

describe('CatalogApi', () => {
  let http: HttpTestingController;
  let api: CatalogApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(CatalogApi);
  });

  afterEach(() => http.verify());

  const list: CatalogList = {
    items: [{ id: 'p-1', sku: 'MUG', name: 'Mug', price: 7.5, currency: 'USD' }],
    nextCursor: 'c2',
    total: 1,
  };

  it('loads a page with only the size when nothing else is set', async () => {
    const answer = firstValueFrom(api.load({ q: '  ', filters: {}, size: 25, after: null, includeTotal: false }));

    const request = http.expectOne((candidate) => candidate.url === '/api/product/catalog/products');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['size']);
    expect(request.request.params.get('size')).toBe('25');
    request.flush(list);

    expect(await answer).toEqual(list);
  });

  it('sends the trimmed search, the cursor and the total request', () => {
    api.load({ q: ' Mug ', filters: {}, size: 10, after: 'c1', includeTotal: true }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === CatalogApi.url);
    const params = request.request.params;
    expect(Object.fromEntries(params.keys().map((key) => [key, params.get(key)]))).toEqual({ size: '10', q: 'Mug', after: 'c1', includeTotal: 'true' });
    request.flush(list);
  });

  it('reads one product', async () => {
    const detail: CatalogDetail = { ...list.items[0]!, description: 'Big mug' };
    const answer = firstValueFrom(api.get('p 1'));

    const request = http.expectOne('/api/product/catalog/products/p%201');
    expect(request.request.method).toBe('GET');
    request.flush(detail);

    expect(await answer).toEqual(detail);
  });
});
