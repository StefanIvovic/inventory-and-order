import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { BACKGROUND } from '../loading/loading.interceptor';
import { ProductDetail, ProductList, ProductsApi } from './products-api';

describe('ProductsApi', () => {
  let http: HttpTestingController;
  let api: ProductsApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(ProductsApi);
  });

  afterEach(() => http.verify());

  const list: ProductList = {
    items: [
      {
        id: 'p-1',
        sku: 'TSHIRT-RED',
        name: 'Red T-shirt',
        price: 19.9,
        currency: 'EUR',
        status: 'active',
        actions: { canEdit: true, canArchive: true, canRestore: false },
      },
    ],
    nextCursor: 'c2',
    total: 1,
    actions: { canCreate: true },
  };

  function params(): Record<string, string | null> {
    const request = http.expectOne((candidate) => candidate.url === ProductsApi.url);
    const all = request.request.params;
    const found = Object.fromEntries(all.keys().map((key) => [key, all.get(key)]));
    request.flush(list);
    return found;
  }

  it('lists with the status and size only when nothing else is set', async () => {
    const answer = firstValueFrom(api.list({ q: '  ', filters: { status: 'active' }, size: 25, after: null, includeTotal: false }));

    const request = http.expectOne((candidate) => candidate.url === '/api/product/products');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['size', 'status']);
    expect(request.request.params.get('status')).toBe('active');
    expect(request.request.params.get('size')).toBe('25');
    request.flush(list);

    expect(await answer).toEqual(list);
  });

  it('sends the trimmed search, the cursor and the total request', () => {
    api.list({ q: ' Red ', filters: { status: 'all' }, size: 10, after: 'c1', includeTotal: true }).subscribe();

    expect(params()).toEqual({ status: 'all', size: '10', q: 'Red', after: 'c1', includeTotal: 'true' });
  });

  it('marks the list as background only when asked', () => {
    const request = { q: '', filters: { status: 'active' }, size: 25, after: null, includeTotal: false };
    api.list(request).subscribe();
    api.list({ ...request, after: 'c2' }, { background: true }).subscribe();

    const [plain, quiet] = http.match((candidate) => candidate.url === ProductsApi.url);
    expect(plain.request.context.get(BACKGROUND)).toBe(false);
    expect(quiet.request.context.get(BACKGROUND)).toBe(true);
    plain.flush(list);
    quiet.flush(list);
  });

  it('reads one product', async () => {
    const detail: ProductDetail = {
      ...list.items[0]!,
      description: 'Cotton',
      createdAt: '2026-11-30T10:00:00Z',
      updatedAt: '2026-11-30T10:00:00Z',
    };
    const answer = firstValueFrom(api.get('p 1'));

    const request = http.expectOne('/api/product/products/p%201');
    expect(request.request.method).toBe('GET');
    request.flush(detail);

    expect(await answer).toEqual(detail);
  });

  it('creates a product', async () => {
    const body = { sku: 'MUG', name: 'Mug', description: null, price: 7.5, currency: 'USD' };
    const answer = firstValueFrom(api.create(body));

    const request = http.expectOne('/api/product/products');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush({ id: 'p-2' }, { status: 201, statusText: 'Created' });

    expect(await answer).toEqual({ id: 'p-2' });
  });

  it('updates a product', () => {
    const body = { name: 'Mug', description: 'Big', price: 8, currency: 'USD' };
    api.update('p-2', body).subscribe();

    const request = http.expectOne('/api/product/products/p-2');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(body);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('archives and restores a product', () => {
    api.archive('p-2').subscribe();
    api.restore('p-2').subscribe();

    const archive = http.expectOne('/api/product/products/p-2/archive');
    const restore = http.expectOne('/api/product/products/p-2/restore');
    expect(archive.request.method).toBe('POST');
    expect(restore.request.method).toBe('POST');
    archive.flush(null, { status: 204, statusText: 'No Content' });
    restore.flush(null, { status: 204, statusText: 'No Content' });
  });
});
