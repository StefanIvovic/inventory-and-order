import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { BACKGROUND } from '../loading/loading.interceptor';
import { AccessApi } from './access-api';
import { AccessService } from './access-services';

const service: AccessService = { label: 'Warehouse', url: '/api/warehouse' };

describe('AccessApi', () => {
  let http: HttpTestingController;
  let api: AccessApi;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(AccessApi);
  });

  afterEach(() => http.verify());

  it("asks the given service for its roles", async () => {
    const answer = firstValueFrom(api.roles(service));

    const request = http.expectOne('/api/warehouse/roles');
    expect(request.request.method).toBe('GET');
    request.flush({ roles: [], canAssign: true });

    expect(await answer).toEqual({ roles: [], canAssign: true });
  });

  it('asks the given service for its staff, leaving out empty parameters', () => {
    api.staff(service, { q: '  ', filters: { role: null }, size: 25, after: null, includeTotal: false }).subscribe();
    const plain = http.expectOne((request) => request.url === '/api/warehouse/staff');
    expect(plain.request.params.keys()).toEqual(['size']);
    expect(plain.request.context.get(BACKGROUND)).toBe(false);
    plain.flush({ items: [], nextCursor: null });

    api.staff(service, { q: ' ann ', filters: { role: 'warehouse.keeper' }, size: 10, after: 'c1', includeTotal: true }, { background: true }).subscribe();
    const filtered = http.expectOne((request) => request.url === '/api/warehouse/staff');
    expect(Object.fromEntries(filtered.request.params.keys().map((key) => [key, filtered.request.params.get(key)]))).toEqual({
      size: '10',
      q: 'ann',
      role: 'warehouse.keeper',
      after: 'c1',
      includeTotal: 'true',
    });
    expect(filtered.request.context.get(BACKGROUND)).toBe(true);
    filtered.flush({ items: [], nextCursor: null, total: 3 });
  });

  it("asks the given service for one person's roles", () => {
    api.userRoles(service, 'a/b').subscribe();

    const request = http.expectOne('/api/warehouse/users/a%2Fb/roles');
    expect(request.request.method).toBe('GET');
    request.flush({ id: 'a/b', email: null, roles: [], actions: { canAssignRoles: true } });
  });

  it('gives and removes a role at the given service', () => {
    api.assign(service, 'u1', 'warehouse.keeper').subscribe();
    const put = http.expectOne('/api/warehouse/users/u1/roles/warehouse.keeper');
    expect(put.request.method).toBe('PUT');
    put.flush(null, { status: 204, statusText: 'No Content' });

    api.remove(service, 'u1', 'warehouse.keeper').subscribe();
    const remove = http.expectOne('/api/warehouse/users/u1/roles/warehouse.keeper');
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null, { status: 204, statusText: 'No Content' });
  });
});
