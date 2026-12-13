import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DataRequest } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';
import { RequestOptions, contextFor } from '../loading/loading.interceptor';
import { RoleList } from '../roles/roles-api';
import { AccessService } from './access-services';

export interface StaffRoleActions {
  canAssignRoles: boolean;
}

export interface StaffMember {
  id: string;
  email: string | null;
  roles: string[];
  actions: StaffRoleActions;
}

export interface StaffRoleList {
  items: StaffMember[];
  nextCursor: string | null;
  total?: number;
}

export type UserRoles = StaffMember;

export interface StaffRoleFilters {
  role: string | null;
}

@Injectable({ providedIn: 'root' })
export class AccessApi {
  private readonly http = inject(HttpClient);

  roles(service: AccessService): Observable<RoleList> {
    return this.http.get<RoleList>(`${service.url}/roles`);
  }

  staff(service: AccessService, request: DataRequest<StaffRoleFilters>, options: RequestOptions = {}): Observable<StaffRoleList> {
    return this.http.get<StaffRoleList>(`${service.url}/staff`, { params: listParams(request), context: contextFor(options) });
  }

  userRoles(service: AccessService, id: string): Observable<UserRoles> {
    return this.http.get<UserRoles>(`${service.url}/users/${encodeURIComponent(id)}/roles`);
  }

  assign(service: AccessService, id: string, role: string): Observable<void> {
    return this.http.put<void>(AccessApi.roleUrl(service, id, role), null);
  }

  remove(service: AccessService, id: string, role: string): Observable<void> {
    return this.http.delete<void>(AccessApi.roleUrl(service, id, role));
  }

  private static roleUrl(service: AccessService, id: string, role: string): string {
    return `${service.url}/users/${encodeURIComponent(id)}/roles/${encodeURIComponent(role)}`;
  }
}
