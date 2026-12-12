import { Component, OnInit, inject, input, model, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { problemOf } from '../problems';
import { Role } from '../roles/roles-api';
import { AccessApi, StaffMember, StaffRoleList } from './access-api';
import { AccessSection, AccessService } from './access-services';
import { PersonRolesDialog, PersonRolesDialogData } from './person-roles-dialog';

const pageSize = 25;

type ListState = { kind: 'loading' } | { kind: 'error' } | { kind: 'loaded' };

@Component({
  selector: 'app-staff-roles-list',
  imports: [MatTableModule, MatButtonModule, MatCardModule, MatIconModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatProgressBarModule],
  template: `
    <mat-card appearance="outlined" class="filters-card">
      <div class="filters">
        <mat-form-field>
          <mat-label>Search email</mat-label>
          <input matInput type="search" data-filter="q" [value]="text()" (input)="typeSearch($event)" (keydown.enter)="applySearch()" />
          <button matIconButton matSuffix type="button" aria-label="Search email" (click)="applySearch()">
            <mat-icon>search</mat-icon>
          </button>
        </mat-form-field>
        <mat-form-field>
          <mat-label>Role</mat-label>
          <mat-select data-filter="role" [value]="role()" (selectionChange)="filterRole($event.value)">
            <mat-option value="">Any</mat-option>
            @for (option of roles(); track option.name) {
              <mat-option [value]="option.name">{{ option.displayName }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
      </div>
    </mat-card>
    <mat-card appearance="outlined" class="list-card">
      @switch (state().kind) {
        @case ('loading') {
          <div class="state">
            <mat-progress-bar mode="indeterminate" aria-label="Loading staff" />
          </div>
        }
        @case ('error') {
          <div class="state">
            <p>Staff could not be loaded.</p>
            <button matButton="outlined" type="button" (click)="reload()"><mat-icon>refresh</mat-icon>Try again</button>
          </div>
        }
        @case ('loaded') {
          @if (items().length === 0) {
            <div class="state">
              <p>Nobody matches. Someone added moments ago can take a few seconds to appear.</p>
            </div>
          } @else {
            <table mat-table [dataSource]="items()">
              <ng-container matColumnDef="email">
                <th mat-header-cell *matHeaderCellDef>Email</th>
                <td mat-cell *matCellDef="let person">{{ person.email ?? 'No email yet' }}</td>
              </ng-container>
              <ng-container matColumnDef="roles">
                <th mat-header-cell *matHeaderCellDef>Roles</th>
                <td mat-cell *matCellDef="let person">{{ roleNames(person) }}</td>
              </ng-container>
              <ng-container matColumnDef="actions">
                <th mat-header-cell *matHeaderCellDef>Actions</th>
                <td mat-cell *matCellDef="let person">
                  @if (person.actions.canAssignRoles) {
                    <button matButton type="button" (click)="manageRoles(person)"><mat-icon>manage_accounts</mat-icon>Roles</button>
                  }
                </td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr>
              <tr mat-row *matRowDef="let row; columns: columns"></tr>
            </table>
          }
        }
      }
      <div class="paging">
        <button matButton type="button" [disabled]="index() === 0" (click)="previous()"><mat-icon>chevron_left</mat-icon>Previous</button>
        <button matButton type="button" [disabled]="!nextCursor()" (click)="next()">Next<mat-icon iconPositionEnd>chevron_right</mat-icon></button>
      </div>
    </mat-card>
  `,
  styles: `
    :host {
      display: block;
      padding-block-start: var(--space-4);
    }
  `,
})
export class StaffRolesList implements OnInit {
  private readonly api = inject(AccessApi);
  private readonly dialog = inject(MatDialog);

  readonly service = input.required<AccessService>();
  readonly roles = input.required<Role[]>();
  readonly q = model('');
  readonly sections = input.required<AccessSection[]>();

  protected readonly columns = ['email', 'roles', 'actions'];
  protected readonly state = signal<ListState>({ kind: 'loading' });
  protected readonly text = signal('');
  protected readonly role = signal('');
  protected readonly items = signal<StaffMember[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly index = signal(0);

  private cursors: (string | null)[] = [null];
  private generation = 0;
  private started = false;

  ngOnInit(): void {
    this.text.set(this.q());
    this.started = true;
    this.restart();
  }

  protected roleNames(person: StaffMember): string {
    const names = person.roles
      .map((name) => this.roles().find((role) => role.name === name)?.displayName)
      .filter((name): name is string => name !== undefined);
    return names.length === 0 ? 'No roles' : names.join(', ');
  }

  protected manageRoles(person: StaffMember): void {
    this.dialog
      .open<PersonRolesDialog, PersonRolesDialogData, boolean>(PersonRolesDialog, {
        data: { person: { id: person.id, email: person.email }, sections: this.sections() },
      })
      .afterClosed()
      .subscribe((changed) => {
        if (changed) {
          this.reload();
        }
      });
  }

  protected typeSearch(event: Event): void {
    this.text.set((event.target as HTMLInputElement).value);
  }

  protected applySearch(): void {
    this.q.set(this.text().trim());
    this.restart();
  }

  protected filterRole(role: string): void {
    this.role.set(role);
    this.restart();
  }

  protected next(): void {
    const after = this.nextCursor();
    if (!after) {
      return;
    }

    this.cursors = [...this.cursors.slice(0, this.index() + 1), after];
    this.index.update((index) => index + 1);
    this.load(after);
  }

  protected previous(): void {
    if (this.index() === 0) {
      return;
    }

    this.index.update((index) => index - 1);
    this.load(this.cursors[this.index()] ?? null);
  }

  reload(): void {
    if (this.started) {
      this.load(this.cursors[this.index()] ?? null);
    }
  }

  private restart(): void {
    this.cursors = [null];
    this.index.set(0);
    this.load(null);
  }

  private load(after: string | null): void {
    const generation = ++this.generation;
    this.state.set({ kind: 'loading' });
    this.api.staff(this.service(), { q: this.q(), role: this.role() || null, size: pageSize, after }).subscribe({
      next: (list: StaffRoleList) => {
        if (generation !== this.generation) {
          return;
        }

        this.items.set(list.items);
        this.nextCursor.set(list.nextCursor);
        this.state.set({ kind: 'loaded' });
      },
      error: (error: unknown) => {
        if (generation !== this.generation) {
          return;
        }

        if (problemOf(error)?.code === 'invalid-cursor') {
          this.restart();
        } else {
          this.state.set({ kind: 'error' });
        }
      },
    });
  }
}
