import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTabsModule } from '@angular/material/tabs';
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
  imports: [MatTabsModule, MatButtonModule, MatProgressBarModule, StaffRolesList],
  template: `
    @if (!allowed) {
      <p>This page isn't available to you.</p>
    } @else {
      <h1>Access</h1>
      @if (loading()) {
        <mat-progress-bar mode="indeterminate" aria-label="Loading access" />
      } @else if (shown().length === 0) {
        <p>You don't have access to assign roles.</p>
      } @else {
        <mat-tab-group animationDuration="0ms">
          @for (tab of shown(); track tab.service.url) {
            <mat-tab [label]="tab.service.label">
              <ng-template matTabContent>
                @switch (tab.state.kind) {
                  @case ('available') {
                    <app-staff-roles-list [service]="tab.service" [roles]="rolesOf(tab)" [sections]="sections()" [(q)]="query" />
                  }
                  @case ('unavailable') {
                    <p>{{ tab.service.label }} is unavailable.</p>
                    <button mat-button type="button" (click)="ask(tab.service)">Try again</button>
                  }
                  @default {
                    <mat-progress-bar mode="indeterminate" [attr.aria-label]="'Loading ' + tab.service.label" />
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
    h1 {
      font: var(--mat-sys-headline-small);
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

  constructor() {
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

  private update(service: AccessService, state: TabState): void {
    if (state.kind !== 'loading') {
      this.retrying.delete(service.url);
    }

    this.tabs.update((tabs) => tabs.map((tab) => (tab.service === service ? { service, state } : tab)));
  }
}
