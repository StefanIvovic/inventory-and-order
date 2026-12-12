import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { forkJoin } from 'rxjs';
import { ConfirmData, ConfirmDialog } from '../confirm-dialog';
import { PageHeader } from '../layout/page-header';
import { LookupSelect, LookupSelectValue } from '../lookups/lookup-select';
import { LookupValue, LookupsApi } from '../lookups/lookups-api';
import { problemOf } from '../problems';
import { Role, RolesApi } from '../roles/roles-api';
import { SessionService } from '../session/session.service';
import { AddStaffDialog } from './add-staff-dialog';
import { StaffFilters, StaffItem, StaffList, UsersApi } from './users-api';

export const pageSizes = [10, 25, 50];
const defaultSize = 25;
const statusList = 'staff-status';
const activeStatus = 'active';
const disabledStatus = 'disabled';
const noFilters: StaffFilters = { q: '', status: null, role: null };

type PageState = { kind: 'not-available' } | { kind: 'loading' } | { kind: 'no-access' } | { kind: 'error' } | { kind: 'loaded' };

@Component({
  selector: 'app-users-page',
  imports: [
    MatTableModule,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressBarModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    DatePipe,
    LookupSelect,
    PageHeader,
  ],
  template: `
    @if (state().kind === 'not-available') {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Users">
        @if (state().kind === 'loaded' && page()?.actions?.canCreate) {
          <button matButton="filled" type="button" (click)="add()"><mat-icon>person_add</mat-icon>Add staff user</button>
        }
      </app-page-header>
      @switch (state().kind) {
        @case ('loading') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <mat-progress-bar mode="indeterminate" aria-label="Loading users" />
            </div>
          </mat-card>
        }
        @case ('no-access') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state"><p>You don't have access to users.</p></div>
          </mat-card>
        }
        @case ('error') {
          <mat-card appearance="outlined" class="list-card">
            <div class="state">
              <p>Users could not be loaded.</p>
              <button matButton="outlined" type="button" (click)="start()"><mat-icon>refresh</mat-icon>Try again</button>
            </div>
          </mat-card>
        }
        @case ('loaded') {
          <mat-card appearance="outlined" class="filters-card">
            <div class="filters">
              <mat-form-field>
                <mat-label>Search email</mat-label>
                <input matInput type="search" data-filter="q" [value]="searchText()" (input)="typeSearch($event)" (keydown.enter)="applySearch()" />
                <button matIconButton matSuffix type="button" aria-label="Search email" (click)="applySearch()">
                  <mat-icon>search</mat-icon>
                </button>
              </mat-form-field>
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
            </div>
          </mat-card>
          <mat-card appearance="outlined" class="list-card">
            @if (items().length === 0) {
              <div class="state">
                <p>No users match these filters.</p>
                <button matButton="outlined" type="button" (click)="clearFilters()"><mat-icon>filter_alt_off</mat-icon>Clear filters</button>
              </div>
            } @else {
              <table mat-table [dataSource]="items()">
                <ng-container matColumnDef="email">
                  <th mat-header-cell *matHeaderCellDef>Email</th>
                  <td mat-cell *matCellDef="let user">{{ user.email }}</td>
                </ng-container>
                <ng-container matColumnDef="roles">
                  <th mat-header-cell *matHeaderCellDef>Roles</th>
                  <td mat-cell *matCellDef="let user">{{ roleNames(user) }}</td>
                </ng-container>
                <ng-container matColumnDef="status">
                  <th mat-header-cell *matHeaderCellDef>Status</th>
                  <td mat-cell *matCellDef="let user">{{ statusName(user) }}</td>
                </ng-container>
                <ng-container matColumnDef="createdAt">
                  <th mat-header-cell *matHeaderCellDef>Created</th>
                  <td mat-cell *matCellDef="let user">{{ user.createdAt | date: 'medium' }}</td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef>Actions</th>
                  <td mat-cell *matCellDef="let user">
                    @if (user.actions.canDisable) {
                      <button matButton class="danger" type="button" (click)="disable(user)"><mat-icon>block</mat-icon>Disable</button>
                    }
                  </td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="columns"></tr>
                <tr mat-row *matRowDef="let row; columns: columns"></tr>
              </table>
            }
            <div class="paging">
              <mat-form-field class="size">
                <mat-label>Rows per page</mat-label>
                <mat-select data-filter="size" [value]="size()" (selectionChange)="resize($event.value)">
                  @for (option of sizes; track option) {
                    <mat-option [value]="option">{{ option }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>
              <span class="range">{{ range() }}</span>
              <button matButton type="button" [disabled]="index() === 0 || fetching()" (click)="previous()"><mat-icon>chevron_left</mat-icon>Previous</button>
              <button matButton type="button" [disabled]="!page()?.nextCursor || fetching()" (click)="next()">
                Next<mat-icon iconPositionEnd>chevron_right</mat-icon>
              </button>
            </div>
          </mat-card>
        }
      }
    }
  `,
})
export class UsersPage {
  private readonly api = inject(UsersApi);
  private readonly rolesApi = inject(RolesApi);
  private readonly lookups = inject(LookupsApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly session = inject(SessionService);

  protected readonly columns = ['email', 'roles', 'status', 'createdAt', 'actions'];
  protected readonly sizes = pageSizes;
  protected readonly state = signal<PageState>({ kind: 'loading' });
  protected readonly statuses = signal<LookupValue[]>([]);
  protected readonly roles = signal<Role[]>([]);
  protected readonly filters = signal<StaffFilters>(noFilters);
  protected readonly searchText = signal('');
  protected readonly size = signal(defaultSize);
  protected readonly index = signal(0);
  protected readonly page = signal<StaffList | null>(null);
  protected readonly total = signal<number | null>(null);
  protected readonly fetching = signal(false);

  private cursors: (string | null)[] = [null];
  private readonly cache = new Map<string, StaffList>();
  private generation = 0;

  protected readonly items = computed(() => this.page()?.items ?? []);

  protected readonly range = computed(() => {
    const count = this.items().length;
    if (count === 0) {
      return '';
    }

    const from = this.index() * this.size() + 1;
    const to = from + count - 1;
    const total = this.total();
    return total === null ? `${from}–${to}` : `${from}–${to} of ${total.toLocaleString('en-US')} users`;
  });

  constructor() {
    const state = this.session.state();
    if (state.kind === 'signed-in' && state.user.userType !== 'platform') {
      this.start();
    } else {
      this.state.set({ kind: 'not-available' });
    }
  }

  protected start(): void {
    this.state.set({ kind: 'loading' });
    this.resetPaging();
    const generation = ++this.generation;
    forkJoin({
      list: this.api.list(this.request(null, true)),
      roles: this.rolesApi.list(),
      statuses: this.lookups.values(statusList),
    }).subscribe({
      next: ({ list, roles, statuses }) => {
        if (generation !== this.generation) {
          return;
        }

        this.roles.set(roles.roles);
        this.statuses.set(statuses);
        this.state.set({ kind: 'loaded' });
        this.show(null, list, true);
      },
      error: (error: unknown) => {
        if (generation === this.generation) {
          this.state.set({ kind: problemOf(error)?.status === 403 ? 'no-access' : 'error' });
        }
      },
    });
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

  protected typeSearch(event: Event): void {
    this.searchText.set((event.target as HTMLInputElement).value);
  }

  protected applySearch(): void {
    this.filter({ q: this.searchText().trim() });
  }

  protected single(value: LookupSelectValue): string | null {
    return typeof value === 'string' ? value : null;
  }

  protected filter(change: Partial<StaffFilters>): void {
    this.filters.update((filters) => ({ ...filters, ...change }));
    this.restart();
  }

  protected clearFilters(): void {
    this.searchText.set('');
    this.filters.set(noFilters);
    this.restart();
  }

  protected resize(size: number): void {
    this.size.set(size);
    this.restart();
  }

  protected next(): void {
    const after = this.page()?.nextCursor;
    if (!after) {
      return;
    }

    this.cursors = [...this.cursors.slice(0, this.index() + 1), after];
    this.index.update((index) => index + 1);
    this.open(after, false);
  }

  protected previous(): void {
    if (this.index() === 0) {
      return;
    }

    this.index.update((index) => index - 1);
    this.open(this.cursors[this.index()] ?? null, false);
  }

  protected add(): void {
    this.dialog
      .open<AddStaffDialog, unknown, string>(AddStaffDialog)
      .afterClosed()
      .subscribe((email) => {
        if (email) {
          this.snackBar.open(`Staff user ${email} added.`, undefined, { duration: 5000 });
          this.restart();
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
            this.restart();
          },
          error: (error: unknown) => {
            const message =
              problemOf(error)?.code === 'cannot-disable-self' ? "You can't disable your own account." : 'The user could not be disabled.';
            this.snackBar.open(message, undefined, { duration: 5000 });
          },
        });
      });
  }

  private restart(): void {
    this.resetPaging();
    this.open(null, true);
  }

  private resetPaging(): void {
    this.cursors = [null];
    this.index.set(0);
    this.cache.clear();
    this.total.set(null);
  }

  private open(after: string | null, includeTotal: boolean): void {
    const cached = this.cache.get(this.key(after));
    if (cached && !includeTotal) {
      this.show(after, cached, false);
      return;
    }

    const generation = ++this.generation;
    this.fetching.set(true);
    this.api.list(this.request(after, includeTotal)).subscribe({
      next: (list) => {
        if (generation === this.generation) {
          this.fetching.set(false);
          this.show(after, list, includeTotal);
        }
      },
      error: (error: unknown) => {
        if (generation !== this.generation) {
          return;
        }

        this.fetching.set(false);
        const problem = problemOf(error);
        if (problem?.code === 'invalid-cursor') {
          this.restart();
        } else {
          this.state.set({ kind: problem?.status === 403 ? 'no-access' : 'error' });
        }
      },
    });
  }

  private show(after: string | null, list: StaffList, withTotal: boolean): void {
    this.cache.set(this.key(after), list);
    this.page.set(list);
    if (withTotal) {
      this.total.set(list.total ?? null);
    }

    this.prefetch(list.nextCursor);
  }

  private prefetch(after: string | null): void {
    if (!after || this.cache.has(this.key(after))) {
      return;
    }

    const key = this.key(after);
    this.api.list(this.request(after, false), { background: true }).subscribe({
      next: (list) => this.cache.set(key, list),
      error: () => undefined,
    });
  }

  private request(after: string | null, includeTotal: boolean) {
    return { ...this.filters(), size: this.size(), after, includeTotal };
  }

  private key(after: string | null): string {
    return JSON.stringify({ ...this.filters(), size: this.size(), after });
  }
}
