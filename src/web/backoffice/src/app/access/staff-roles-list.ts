import { Component, inject, input, model, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { DataActions, DataColumn, DataFilters } from '../data-table/column';
import { DataSource } from '../data-table/data-source';
import { DataTable } from '../data-table/data-table';
import { Role } from '../roles/roles-api';
import { AccessApi, StaffMember, StaffRoleFilters, StaffRoleList } from './access-api';
import { AccessSection, AccessService } from './access-services';
import { PersonRolesDialog, PersonRolesDialogData } from './person-roles-dialog';

const noFilters: StaffRoleFilters = { role: null };

@Component({
  selector: 'app-staff-roles-list',
  imports: [MatButtonModule, MatIconModule, MatFormFieldModule, MatSelectModule, DataTable, DataColumn, DataActions, DataFilters],
  template: `
    <app-data-table
      [source]="source"
      noun="staff"
      searchLabel="Search email"
      emptyText="Nobody matches. Someone added moments ago can take a few seconds to appear."
      [(search)]="q"
      [(filters)]="filters"
      [defaults]="noFilters"
    >
      <ng-container appFilters>
        <mat-form-field>
          <mat-label>Role</mat-label>
          <mat-select data-filter="role" [value]="filters().role" (selectionChange)="filters.set({ role: $event.value })">
            <mat-option [value]="null">Any</mat-option>
            @for (option of roles(); track option.name) {
              <mat-option [value]="option.name">{{ option.displayName }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
      </ng-container>
      <ng-template appColumn="email" header="Email" let-person>{{ person.email ?? 'No email yet' }}</ng-template>
      <ng-template appColumn="roles" header="Roles" let-person>{{ roleNames(person) }}</ng-template>
      <ng-template appActions let-person>
        @if (person.actions.canAssignRoles) {
          <button matButton type="button" (click)="manageRoles(person)"><mat-icon>manage_accounts</mat-icon>Roles</button>
        }
      </ng-template>
    </app-data-table>
  `,
  styles: `
    :host {
      display: block;
      padding-block-start: var(--space-4);
    }
  `,
})
export class StaffRolesList {
  private readonly api = inject(AccessApi);
  private readonly dialog = inject(MatDialog);
  private readonly table = viewChild.required<DataTable<StaffRoleFilters, StaffMember, StaffRoleList>>(DataTable);

  readonly service = input.required<AccessService>();
  readonly roles = input.required<Role[]>();
  readonly q = model('');
  readonly sections = input.required<AccessSection[]>();

  protected readonly noFilters = noFilters;
  protected readonly filters = signal(noFilters);
  protected readonly source: DataSource<StaffRoleFilters, StaffMember, StaffRoleList> = {
    load: (request, options) => this.api.staff(this.service(), request, options),
  };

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
          this.table().reload();
        }
      });
  }
}
