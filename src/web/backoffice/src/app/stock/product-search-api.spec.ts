import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { ProductMatchList, ProductSearchApi } from './product-search-api';

describe('ProductSearchApi', () => {
  let http: HttpTestingController;
  let api: ProductSearchApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ProductSearchApi);
  });

  afterEach(() => http.verify());

  it.each([
    [{ q: '  ', size: 10, after: null }, { size: '10' }],
    [{ q: ' mug ', size: 10, after: 'c1' }, { size: '10', q: 'mug', after: 'c1' }],
  ])("searches Inventory's products with %j", async (request, params) => {
    const answer: ProductMatchList = { items: [{ id: 'p-1', sku: 'MUG', name: 'Mug' }], nextCursor: 'c2' };
    const found = firstValueFrom(api.search(request));

    const sent = http.expectOne((candidate) => candidate.url === '/api/inventory/products');
    expect(sent.request.method).toBe('GET');
    expect(Object.fromEntries(sent.request.params.keys().map((key) => [key, sent.request.params.get(key)]))).toEqual(params);
    sent.flush(answer);

    expect(await found).toEqual(answer);
  });
});
