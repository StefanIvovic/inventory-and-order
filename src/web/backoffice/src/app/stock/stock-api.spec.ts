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
    const answer = firstValueFrom(api.list({ q: '  ', warehouseId: null, size: 25, after: null, includeTotal: false }));

    const request = http.expectOne((candidate) => candidate.url === '/api/inventory/stock');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['size']);
    expect(request.request.params.get('size')).toBe('25');
    request.flush(list);

    expect(await answer).toEqual(list);
  });

  it('sends the trimmed search, the warehouse, the cursor and the total request', () => {
    api.list({ q: ' Mug ', warehouseId: 'w-1', size: 10, after: 'c1', includeTotal: true }).subscribe();

    expect(params()).toEqual({ size: '10', q: 'Mug', warehouseId: 'w-1', after: 'c1', includeTotal: 'true' });
  });

  it('marks the list as background only when asked', () => {
    const request = { q: '', warehouseId: null, size: 25, after: null, includeTotal: false };
    api.list(request).subscribe();
    api.list({ ...request, after: 'c2' }, { background: true }).subscribe();

    const [plain, quiet] = http.match((candidate) => candidate.url === StockApi.url);
    expect(plain.request.context.get(BACKGROUND)).toBe(false);
    expect(quiet.request.context.get(BACKGROUND)).toBe(true);
    plain.flush(list);
    quiet.flush(list);
  });
});
