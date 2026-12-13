import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DataRequest } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';
import { RequestOptions, contextFor } from '../loading/loading.interceptor';

export interface TenantItem {
  id: string;
  slug: string;
  name: string;
  createdAt: string;
}

export interface TenantList {
  items: TenantItem[];
  nextCursor: string | null;
  total?: number;
  actions: { canCreate: boolean };
}

export interface NewTenant {
  slug: string;
  name: string;
  adminEmail: string;
  adminPassword: string;
}

export interface CreatedTenant {
  id: string;
  slug: string;
  adminUserId: string;
}

@Injectable({ providedIn: 'root' })
export class TenantsApi {
  static readonly url = '/api/identity/tenants';

  private readonly http = inject(HttpClient);

  list(request: DataRequest<object>, options: RequestOptions = {}): Observable<TenantList> {
    return this.http.get<TenantList>(TenantsApi.url, { params: listParams(request), context: contextFor(options) });
  }

  create(tenant: NewTenant): Observable<CreatedTenant> {
    return this.http.post<CreatedTenant>(TenantsApi.url, tenant);
  }
}
