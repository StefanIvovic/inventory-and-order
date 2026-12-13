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
    const answer = firstValueFrom(api.list({ q: '  ', filters: { status: 'active' }, size: 25, after: null, includeTotal: false }));

    const request = http.expectOne((candidate) => candidate.url === '/api/inventory/warehouses');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.keys()).toEqual(['size', 'status']);
    expect(request.request.params.get('status')).toBe('active');
    expect(request.request.params.get('size')).toBe('25');
    request.flush(list);

    expect(await answer).toEqual(list);
  });

  it('sends the trimmed search, the cursor and the total request', () => {
    api.list({ q: ' Main ', filters: { status: 'all' }, size: 10, after: 'c1', includeTotal: true }).subscribe();

    expect(params()).toEqual({ status: 'all', size: '10', q: 'Main', after: 'c1', includeTotal: 'true' });
  });

  it('marks the list as background only when asked', () => {
    const request = { q: '', filters: { status: 'active' }, size: 25, after: null, includeTotal: false };
    api.list(request).subscribe();
    api.list({ ...request, after: 'c2' }, { background: true }).subscribe();

    const [plain, quiet] = http.match((candidate) => candidate.url === WarehousesApi.url);
    expect(plain.request.context.get(BACKGROUND)).toBe(false);
    expect(quiet.request.context.get(BACKGROUND)).toBe(true);
    plain.flush(list);
    quiet.flush(list);
  });

  it('reads one warehouse', async () => {
    const item = list.items[0]!;
    const answer = firstValueFrom(api.get('w 1'));

    const request = http.expectOne('/api/inventory/warehouses/w%201');
    expect(request.request.method).toBe('GET');
    request.flush(item);

    expect(await answer).toEqual(item);
  });

  it('creates a warehouse', async () => {
    const body = { code: 'EAST', name: 'East hub', address: '2 Quay' };
    const answer = firstValueFrom(api.create(body));

    const request = http.expectOne('/api/inventory/warehouses');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(body);
    request.flush({ ...list.items[0], ...body, id: 'w-2' }, { status: 201, statusText: 'Created' });

    expect((await answer).id).toBe('w-2');
  });

  it('changes a warehouse', () => {
    const body = { name: 'East hub', address: '3 Quay' };
    api.update('w-2', body).subscribe();

    const request = http.expectOne('/api/inventory/warehouses/w-2');
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(body);
    request.flush({ ...list.items[0], ...body });
  });

  it('deactivates a warehouse', () => {
    api.deactivate('w-2').subscribe();

    const request = http.expectOne('/api/inventory/warehouses/w-2/deactivate');
    expect(request.request.method).toBe('POST');
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('reads every warehouse, active or not, page by page in the background', async () => {
    const answer = firstValueFrom(api.all());

    const first = http.expectOne((candidate) => candidate.url === WarehousesApi.url && !candidate.params.has('after'));
    expect(first.request.params.keys()).toEqual(['size', 'status']);
    expect(first.request.params.get('status')).toBe('all');
    expect(first.request.params.get('size')).toBe('100');
    expect(first.request.context.get(BACKGROUND)).toBe(true);
    first.flush({ ...list, nextCursor: 'c2' });
    const second = http.expectOne((candidate) => candidate.url === WarehousesApi.url && candidate.params.get('after') === 'c2');
    expect(second.request.context.get(BACKGROUND)).toBe(true);
    second.flush({ ...list, items: [{ ...list.items[0]!, id: 'w-2', code: 'EAST' }], nextCursor: null });

    expect((await answer).map((warehouse) => warehouse.code)).toEqual(['MAIN', 'EAST']);
  });
});
