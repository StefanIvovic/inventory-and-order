import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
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
}

export type UserRoles = StaffMember;

export interface StaffRoleRequest {
  q: string;
  role: string | null;
  size: number;
  after: string | null;
}

@Injectable({ providedIn: 'root' })
export class AccessApi {
  private readonly http = inject(HttpClient);

  roles(service: AccessService): Observable<RoleList> {
    return this.http.get<RoleList>(`${service.url}/roles`);
  }

  staff(service: AccessService, request: StaffRoleRequest): Observable<StaffRoleList> {
    let params = new HttpParams().set('size', request.size);
    const q = request.q.trim();
    if (q !== '') {
      params = params.set('q', q);
    }

    if (request.role) {
      params = params.set('role', request.role);
    }

    if (request.after) {
      params = params.set('after', request.after);
    }

    return this.http.get<StaffRoleList>(`${service.url}/staff`, { params });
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
