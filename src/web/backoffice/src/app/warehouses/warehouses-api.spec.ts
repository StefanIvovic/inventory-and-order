import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { BACKGROUND } from '../loading/loading.interceptor';
import { WarehouseList, WarehousesApi, inventoryService } from './warehouses-api';

describe('WarehousesApi', () => {
  let http: HttpTestingController;
  let api: WarehousesApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(WarehousesApi);
  });

  afterEach(() => http.verify());

  const list: WarehouseList = {
    items: [
      {
        id: 'w-1',
        code: 'MAIN',
        name: 'Main warehouse',
        address: '1 Dock Road',
        status: 'active',
        actions: { canEdit: true, canDeactivate: true },
      },
    ],
    nextCursor: 'c2',
    total: 1,
    actions: { canCreate: true },
  };

  function params(): Record<string, string | null> {
    const request = http.expectOne((candidate) => candidate.url === WarehousesApi.url);
    const all = request.request.params;
    const found = Object.fromEntries(all.keys().map((key) => [key, all.get(key)]));
    request.flush(list);
    return found;
  }

  it('is served by Inventory', () => {
    expect(inventoryService).toBe('/api/inventory');
    expect(WarehousesApi.url).toBe('/api/inventory/warehouses');
  });

  it('lists with the status and size only when nothing else is set', async () => {
    const answer = firstValueFrom(api.list({ q: '  ', status: 'active', size: 25, after: null, includeTotal: false }));

    const request = http.expectOne((candidate) => candidate.url === '/api/inventory/warehouses');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['status', 'size']);
    expect(request.request.params.get('status')).toBe('active');
    expect(request.request.params.get('size')).toBe('25');
    request.flush(list);

    expect(await answer).toEqual(list);
  });

  it('sends the trimmed search, the cursor and the total request', () => {
    api.list({ q: ' Main ', status: 'all', size: 10, after: 'c1', includeTotal: true }).subscribe();

    expect(params()).toEqual({ status: 'all', size: '10', q: 'Main', after: 'c1', includeTotal: 'true' });
  });

  it('marks the list as background only when asked', () => {
    const request = { q: '', status: 'active', size: 25, after: null, includeTotal: false };
    api.list(request).subscribe();
    api.list({ ...request, after: 'c2' }, { background: true }).subscribe();

    const [plain, quiet] = http.match((candidate) => candidate.url === WarehousesApi.url);
    expect(plain.request.context.get(BACKGROUND)).toBe(false);
    expect(quiet.request.context.get(BACKGROUND)).toBe(true);
    plain.flush(list);
    quiet.flush(list);
  });
});
