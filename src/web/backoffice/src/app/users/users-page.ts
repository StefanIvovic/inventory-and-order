import { DatePipe } from '@angular/common';
import { Component, inject, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { forkJoin, tap } from 'rxjs';
import { ConfirmData, ConfirmDialog } from '../confirm-dialog';
import { DataActions, DataColumn, DataFilters } from '../data-table/column';
import { DataSource } from '../data-table/data-source';
import { DataTable } from '../data-table/data-table';
import { PageHeader } from '../layout/page-header';
import { LookupSelect, LookupSelectValue } from '../lookups/lookup-select';
import { LookupValue, LookupsApi } from '../lookups/lookups-api';
import { problemOf } from '../problems';
import { Role, RolesApi } from '../roles/roles-api';
import { SessionService } from '../session/session.service';
import { AddStaffDialog } from './add-staff-dialog';
import { StaffFilters, StaffItem, StaffList, UsersApi } from './users-api';

const statusList = 'staff-status';
const activeStatus = 'active';
const disabledStatus = 'disabled';
const noFilters: StaffFilters = { status: null, role: null };

@Component({
  selector: 'app-users-page',
  imports: [
    MatButtonModule,
    MatIconModule,
    MatFormFieldModule,
    MatSelectModule,
    DatePipe,
    LookupSelect,
    PageHeader,
    DataTable,
    DataColumn,
    DataActions,
    DataFilters,
  ],
  template: `
    @if (!available) {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Users">
        @if (canCreate()) {
          <button matButton="filled" type="button" (click)="add()"><mat-icon>person_add</mat-icon>Add staff user</button>
        }
      </app-page-header>
      <app-data-table [source]="source" noun="users" searchLabel="Search email" [(filters)]="filters" [defaults]="noFilters" [prepare]="prepare">
        <ng-container appFilters>
          <app-lookup-select
            data-filter="status"
            typeCode="staff-status"
            label="Status"
            emptyLabel="All"
            [value]="filters().status"
            (valueChange)="filter({ status: single($event) })"
          />
          <mat-form-field>
            <mat-label>Role</mat-label>
            <mat-select data-filter="role" [value]="filters().role" (selectionChange)="filter({ role: $event.value })">
              <mat-option [value]="null">Any</mat-option>
              @for (role of roles(); track role.name) {
                <mat-option [value]="role.name">{{ role.displayName }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        </ng-container>
        <ng-template appColumn="email" header="Email" let-user>{{ user.email }}</ng-template>
        <ng-template appColumn="roles" header="Roles" let-user>{{ roleNames(user) }}</ng-template>
        <ng-template appColumn="status" header="Status" let-user>{{ statusName(user) }}</ng-template>
        <ng-template appColumn="createdAt" header="Created" let-user>{{ user.createdAt | date: 'medium' }}</ng-template>
        <ng-template appActions let-user>
          @if (user.actions.canDisable) {
            <button matButton class="danger" type="button" (click)="disable(user)"><mat-icon>block</mat-icon>Disable</button>
          }
        </ng-template>
      </app-data-table>
    }
  `,
})
export class UsersPage {
  private readonly api = inject(UsersApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly table = viewChild<DataTable<StaffFilters, StaffItem, StaffList>>(DataTable);

  protected readonly available = isStaff(inject(SessionService).state());
  protected readonly noFilters = noFilters;
  protected readonly filters = signal(noFilters);
  protected readonly statuses = signal<LookupValue[]>([]);
  protected readonly roles = signal<Role[]>([]);
  protected readonly source: DataSource<StaffFilters, StaffItem, StaffList> = { load: (request, options) => this.api.list(request, options) };
  protected readonly prepare = forkJoin({ roles: inject(RolesApi).list(), statuses: inject(LookupsApi).values(statusList) }).pipe(
    tap(({ roles, statuses }) => {
      this.roles.set(roles.roles);
      this.statuses.set(statuses);
    }),
  );

  protected canCreate(): boolean {
    const table = this.table();
    return (table?.state() === 'loaded' || table?.state() === 'empty') && table.current()?.actions.canCreate === true;
  }

  protected roleNames(user: StaffItem): string {
    const names = user.roles
      .map((name) => this.roles().find((role) => role.name === name)?.displayName)
      .filter((name): name is string => name !== undefined);
    return names.length === 0 ? 'No roles' : names.join(', ');
  }

  protected statusName(user: StaffItem): string {
    const code = user.disabled ? disabledStatus : activeStatus;
    return this.statuses().find((status) => status.code === code)?.name ?? '';
  }

  protected single(value: LookupSelectValue): string | null {
    return typeof value === 'string' ? value : null;
  }

  protected filter(change: Partial<StaffFilters>): void {
    this.filters.update((filters) => ({ ...filters, ...change }));
  }

  protected add(): void {
    this.dialog
      .open<AddStaffDialog, unknown, string>(AddStaffDialog)
      .afterClosed()
      .subscribe((email) => {
        if (email) {
          this.snackBar.open(`Staff user ${email} added.`, undefined, { duration: 5000 });
          this.table()?.restart();
        }
      });
  }

  protected disable(user: StaffItem): void {
    this.dialog
      .open<ConfirmDialog, ConfirmData, boolean>(ConfirmDialog, {
        data: {
          title: 'Disable user',
          text: `Disable ${user.email}? They will lose access to the backoffice.`,
          confirm: 'Disable',
          destructive: true,
        },
      })
      .afterClosed()
      .subscribe((confirmed) => {
        if (!confirmed) {
          return;
        }

        this.api.disable(user.id).subscribe({
          next: () => {
            this.snackBar.open(`${user.email} disabled.`, undefined, { duration: 5000 });
            this.table()?.restart();
          },
          error: (error: unknown) => {
            const message =
              problemOf(error)?.code === 'cannot-disable-self' ? "You can't disable your own account." : 'The user could not be disabled.';
            this.snackBar.open(message, undefined, { duration: 5000 });
          },
        });
      });
  }
}

function isStaff(state: ReturnType<SessionService['state']>): boolean {
  return state.kind === 'signed-in' && state.user.userType !== 'platform';
}
