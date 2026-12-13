import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DataRequest } from '../data-table/data-source';
import { listParams } from '../data-table/list-params';
import { RequestOptions, contextFor } from '../loading/loading.interceptor';

export interface StaffItem {
  id: string;
  email: string;
  userType: string;
  disabled: boolean;
  roles: string[];
  createdAt: string;
  actions: { canDisable: boolean; canAssignRoles: boolean };
}

export interface StaffList {
  items: StaffItem[];
  nextCursor: string | null;
  total?: number;
  actions: { canCreate: boolean };
}

export interface StaffFilters {
  status: string | null;
  role: string | null;
}

export interface NewStaffUser {
  email: string;
  password: string;
}

@Injectable({ providedIn: 'root' })
export class UsersApi {
  static readonly url = '/api/identity/users';

  private readonly http = inject(HttpClient);

  list(request: DataRequest<StaffFilters>, options: RequestOptions = {}): Observable<StaffList> {
    return this.http.get<StaffList>(UsersApi.url, { params: listParams(request), context: contextFor(options) });
  }

  create(user: NewStaffUser): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(UsersApi.url, user);
  }

  disable(id: string): Observable<void> {
    return this.http.post<void>(`${UsersApi.url}/${encodeURIComponent(id)}/disable`, null);
  }
}
