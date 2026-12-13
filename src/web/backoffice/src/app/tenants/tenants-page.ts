import { DatePipe } from '@angular/common';
import { Component, inject, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar } from '@angular/material/snack-bar';
import { DataColumn } from '../data-table/column';
import { DataSource } from '../data-table/data-source';
import { DataTable } from '../data-table/data-table';
import { PageHeader } from '../layout/page-header';
import { SessionService } from '../session/session.service';
import { CreateTenantDialog } from './create-tenant-dialog';
import { TenantItem, TenantList, TenantsApi } from './tenants-api';

@Component({
  selector: 'app-tenants-page',
  imports: [MatButtonModule, MatIconModule, DatePipe, PageHeader, DataTable, DataColumn],
  template: `
    @if (!available) {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Tenants">
        @if (canCreate()) {
          <button matButton="filled" type="button" (click)="create()"><mat-icon>add</mat-icon>Create tenant</button>
        }
      </app-page-header>
      <app-data-table
        [source]="source"
        noun="tenants"
        searchLabel="Search tenants"
        wideSearch
        [searchMaxLength]="200"
        emptyText="No tenants match this search."
        noneText="No tenants yet."
      >
        <ng-template appColumn="slug" header="Identifier" let-tenant>{{ tenant.slug }}</ng-template>
        <ng-template appColumn="name" header="Name" let-tenant>{{ tenant.name }}</ng-template>
        <ng-template appColumn="createdAt" header="Created" let-tenant>{{ tenant.createdAt | date: 'medium' }}</ng-template>
      </app-data-table>
    }
  `,
})
export class TenantsPage {
  private readonly api = inject(TenantsApi);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly table = viewChild<DataTable<object, TenantItem, TenantList>>(DataTable);
  private readonly session = inject(SessionService).state();

  protected readonly available = this.session.kind === 'signed-in' && this.session.user.userType === 'platform';
  protected readonly source: DataSource<object, TenantItem, TenantList> = { load: (request, options) => this.api.list(request, options) };

  protected canCreate(): boolean {
    const table = this.table();
    return (table?.state() === 'loaded' || table?.state() === 'empty') && table.current()?.actions.canCreate === true;
  }

  protected create(): void {
    this.dialog
      .open<CreateTenantDialog, unknown, string>(CreateTenantDialog)
      .afterClosed()
      .subscribe((slug) => {
        if (slug) {
          this.snackBar.open(`Tenant ${slug} created.`, undefined, { duration: 5000 });
          this.table()?.restart();
        }
      });
  }
}
