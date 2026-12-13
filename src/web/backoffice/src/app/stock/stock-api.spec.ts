import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { BACKGROUND } from '../loading/loading.interceptor';
import { StockApi, StockList } from './stock-api';

describe('StockApi', () => {
  let http: HttpTestingController;
  let api: StockApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(StockApi);
  });

  afterEach(() => http.verify());

  const list: StockList = {
    items: [
      {
        productId: 'p-1',
        sku: 'MUG',
        productName: 'Mug',
        warehouseId: 'w-1',
        warehouseCode: 'MAIN',
        onHand: 12,
        actions: { canAdjust: true },
      },
    ],
    nextCursor: 'c2',
    total: 1,
    actions: { canReceive: true },
  };

  function params(): Record<string, string | null> {
    const request = http.expectOne((candidate) => candidate.url === StockApi.url);
    const all = request.request.params;
    const found = Object.fromEntries(all.keys().map((key) => [key, all.get(key)]));
    request.flush(list);
    return found;
  }

  it('lists with the size only when nothing else is set', async () => {
    const answer = firstValueFrom(api.list({ q: '  ', filters: { warehouseId: null }, size: 25, after: null, includeTotal: false }));

    const request = http.expectOne((candidate) => candidate.url === '/api/inventory/stock');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['size']);
    expect(request.request.params.get('size')).toBe('25');
    request.flush(list);

    expect(await answer).toEqual(list);
  });

  it('sends the trimmed search, the warehouse, the cursor and the total request', () => {
    api.list({ q: ' Mug ', filters: { warehouseId: 'w-1' }, size: 10, after: 'c1', includeTotal: true }).subscribe();

    expect(params()).toEqual({ size: '10', q: 'Mug', warehouseId: 'w-1', after: 'c1', includeTotal: 'true' });
  });

  it('marks the list as background only when asked', () => {
    const request = { q: '', filters: { warehouseId: null }, size: 25, after: null, includeTotal: false };
    api.list(request).subscribe();
    api.list({ ...request, after: 'c2' }, { background: true }).subscribe();

    const [plain, quiet] = http.match((candidate) => candidate.url === StockApi.url);
    expect(plain.request.context.get(BACKGROUND)).toBe(false);
    expect(quiet.request.context.get(BACKGROUND)).toBe(true);
    plain.flush(list);
    quiet.flush(list);
  });

  it('reads a page of history for one product in one warehouse', async () => {
    const page = {
      items: [{ id: 'e-1', at: '2026-12-01T10:00:00Z', kind: 'received', quantity: 5, onHandAfter: 5, userEmail: 'a@acme.test' }],
      nextCursor: null,
    };
    const answer = firstValueFrom(api.entries('p 1', 'w-1', { q: '', filters: { kind: null, reason: null }, size: 25, after: null, includeTotal: false }));

    const request = http.expectOne((candidate) => candidate.url === '/api/inventory/stock/p%201/w-1/entries');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['size']);
    expect(request.request.params.get('size')).toBe('25');
    request.flush(page);

    expect(await answer).toEqual(page);
  });

  it('sends the history search, filters, cursor and total when set', () => {
    api.entries('p-1', 'w-1', { q: ' ann ', filters: { kind: 'adjustment', reason: 'damaged' }, size: 10, after: 'c2', includeTotal: true }).subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/inventory/stock/p-1/w-1/entries');
    expect(Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]))).toEqual({
      size: '10',
      q: 'ann',
      kind: 'adjustment',
      reason: 'damaged',
      after: 'c2',
      includeTotal: 'true',
    });
    request.flush({ items: [], nextCursor: null, total: 0 });
  });

  it('receives stock with the idempotency key in the header', async () => {
    const body = { productId: 'p-1', warehouseId: 'w-1', quantity: 10 };
    const answer = firstValueFrom(api.receive(body, 'key-1'));

    const request = http.expectOne('/api/inventory/stock/receipts');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    expect(request.request.headers.get('Idempotency-Key')).toBe('key-1');
    request.flush({ entryId: 'e-1', onHand: 10 }, { status: 201, statusText: 'Created' });

    expect(await answer).toEqual({ entryId: 'e-1', onHand: 10 });
  });

  it('adjusts stock with the idempotency key in the header', async () => {
    const body = { productId: 'p-1', warehouseId: 'w-1', quantity: -3, reason: 'damaged' };
    const answer = firstValueFrom(api.adjust(body, 'key-2'));

    const request = http.expectOne('/api/inventory/stock/adjustments');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    expect(request.request.headers.get('Idempotency-Key')).toBe('key-2');
    request.flush({ entryId: 'e-2', onHand: 7 }, { status: 201, statusText: 'Created' });

    expect(await answer).toEqual({ entryId: 'e-2', onHand: 7 });
  });
});
