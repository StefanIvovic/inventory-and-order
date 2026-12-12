import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { ActivatedRoute, Router } from '@angular/router';
import { BreadcrumbService } from '../layout/breadcrumb.service';
import { PageHeader } from '../layout/page-header';
import { problemOf } from '../problems';
import { Role } from '../roles/roles-api';
import { SessionService } from '../session/session.service';
import { AccessApi } from './access-api';
import { AccessSection, AccessService, AccessServices } from './access-services';
import { StaffRolesList } from './staff-roles-list';

type TabState = { kind: 'loading' } | { kind: 'hidden' } | { kind: 'unavailable' } | { kind: 'available'; roles: Role[] };

interface Tab {
  service: AccessService;
  state: TabState;
}

@Component({
  selector: 'app-access-page',
  imports: [MatTabsModule, MatButtonModule, MatCardModule, MatIconModule, MatProgressBarModule, PageHeader, StaffRolesList],
  template: `
    @if (!allowed) {
      <p>This page isn't available to you.</p>
    } @else {
      <app-page-header title="Access" />
      @if (loading()) {
        <mat-card appearance="outlined" class="list-card">
          <div class="state">
            <mat-progress-bar mode="indeterminate" aria-label="Loading access" />
          </div>
        </mat-card>
      } @else if (shown().length === 0) {
        <mat-card appearance="outlined" class="list-card">
          <div class="state"><p>You don't have access to assign roles.</p></div>
        </mat-card>
      } @else {
        <mat-tab-group animationDuration="0ms" [selectedIndex]="selectedIndex()" (selectedIndexChange)="select($event)">
          @for (tab of shown(); track tab.service.url) {
            <mat-tab [label]="tab.service.label">
              <ng-template matTabContent>
                @switch (tab.state.kind) {
                  @case ('available') {
                    <app-staff-roles-list [service]="tab.service" [roles]="rolesOf(tab)" [sections]="sections()" [(q)]="query" />
                  }
                  @case ('unavailable') {
                    <mat-card appearance="outlined" class="list-card tab-card">
                      <div class="state">
                        <p>{{ tab.service.label }} is unavailable.</p>
                        <button matButton="outlined" type="button" (click)="ask(tab.service)"><mat-icon>refresh</mat-icon>Try again</button>
                      </div>
                    </mat-card>
                  }
                  @default {
                    <mat-card appearance="outlined" class="list-card tab-card">
                      <div class="state">
                        <mat-progress-bar mode="indeterminate" [attr.aria-label]="'Loading ' + tab.service.label" />
                      </div>
                    </mat-card>
                  }
                }
              </ng-template>
            </mat-tab>
          }
        </mat-tab-group>
      }
    }
  `,
  styles: `
    .tab-card {
      margin-block-start: var(--space-4);
    }
  `,
})
export class AccessPage {
  private readonly api = inject(AccessApi);
  private readonly session = inject(SessionService);

  protected readonly allowed: boolean;
  protected readonly query = signal('');
  private readonly tabs = signal<Tab[]>([]);

  protected readonly loading = computed(() => this.tabs().some((tab) => tab.state.kind === 'loading' && !this.retrying.has(tab.service.url)));
  protected readonly shown = computed(() => this.tabs().filter((tab) => tab.state.kind !== 'hidden'));
  protected readonly sections = computed<AccessSection[]>(() =>
    this.tabs().flatMap((tab) => (tab.state.kind === 'available' ? [{ service: tab.service, roles: tab.state.roles }] : [])),
  );

  private readonly retrying = new Set<string>();
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly breadcrumbs = inject(BreadcrumbService);
  private readonly requested = signal(this.route.snapshot.queryParamMap.get('service'));

  protected readonly selectedIndex = computed(() => {
    const index = this.shown().findIndex((tab) => this.codeOf(tab.service) === this.requested());
    return index < 0 ? 0 : index;
  });

  private readonly reportTab = computed(() => this.shown()[this.selectedIndex()]?.service.label ?? null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.breadcrumbs.tab.set(null));
    const state = this.session.state();
    this.allowed = state.kind === 'signed-in' && state.user.userType !== 'platform';
    if (!this.allowed) {
      return;
    }

    const services = inject(AccessServices);
    this.tabs.set(services.map((service) => ({ service, state: { kind: 'loading' } })));
    for (const service of services) {
      this.ask(service);
    }
  }

  protected select(index: number): void {
    const service = this.shown()[index]?.service;
    if (!service) {
      return;
    }

    this.requested.set(this.codeOf(service));
    this.breadcrumbs.tab.set(service.label);
    void this.router.navigate([], { relativeTo: this.route, queryParams: { service: this.codeOf(service) }, replaceUrl: true });
  }

  protected rolesOf(tab: Tab): Role[] {
    return tab.state.kind === 'available' ? tab.state.roles : [];
  }

  protected ask(service: AccessService): void {
    if (this.tabs().find((tab) => tab.service === service)?.state.kind === 'unavailable') {
      this.retrying.add(service.url);
      this.update(service, { kind: 'loading' });
    }

    this.api.roles(service).subscribe({
      next: (list) => this.update(service, list.canAssign ? { kind: 'available', roles: list.roles } : { kind: 'hidden' }),
      error: (error: unknown) => this.update(service, problemOf(error)?.status === 403 ? { kind: 'hidden' } : { kind: 'unavailable' }),
    });
  }

  private codeOf(service: AccessService): string {
    return service.label.toLowerCase();
  }

  private update(service: AccessService, state: TabState): void {
    if (state.kind !== 'loading') {
      this.retrying.delete(service.url);
    }

    this.tabs.update((tabs) => tabs.map((tab) => (tab.service === service ? { service, state } : tab)));
    this.breadcrumbs.tab.set(this.loading() ? null : this.reportTab());
  }
}
