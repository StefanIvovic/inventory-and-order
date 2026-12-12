import { LiveAnnouncer } from '@angular/cdk/a11y';
import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AppFooter } from '../layout/app-footer';
import { Breadcrumbs } from '../layout/breadcrumbs';
import { LoadingService } from '../loading/loading.service';
import { LookupValue, LookupsApi } from '../lookups/lookups-api';
import { entriesFor } from '../navigation';
import { SessionService } from '../session/session.service';
import { ThemeMenu } from '../theme/theme-menu';

const userTypeList = 'user-type';

@Component({
  selector: 'app-shell',
  imports: [
    MatToolbarModule,
    MatButtonModule,
    MatMenuModule,
    MatProgressBarModule,
    MatSidenavModule,
    MatListModule,
    MatIconModule,
    MatTooltipModule,
    Breadcrumbs,
    AppFooter,
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    ThemeMenu,
  ],
  template: `
    <mat-toolbar>
      @if (handset()) {
        <button matIconButton type="button" aria-label="Menu" matTooltip="Menu" (click)="navigation.toggle()">
          <mat-icon>menu</mat-icon>
        </button>
      }
      <span class="title" [attr.title]="title()">{{ title() }}</span>
      <span class="spacer"></span>
      <app-theme-menu />
      @if (user(); as current) {
        @if (handset()) {
          <button matIconButton type="button" aria-label="User menu" [matTooltip]="current.email ?? current.userId" [matMenuTriggerFor]="menu">
            <mat-icon>account_circle</mat-icon>
          </button>
        } @else {
          @if (role(); as name) {
            <span class="role">{{ name }}</span>
          }
          <button mat-button type="button" aria-label="User menu" [matMenuTriggerFor]="menu">
            {{ current.email ?? current.userId }}
          </button>
        }
      }
      <mat-menu #menu="matMenu">
        <button mat-menu-item type="button" (click)="session.signOut()">Sign out</button>
      </mat-menu>
    </mat-toolbar>
    <div class="loading">
      @if (loading.visible()) {
        <mat-progress-bar mode="indeterminate" aria-label="Loading" />
      }
    </div>
    @if (session.retryNeeded()) {
      <div class="banner" role="status">
        <span>Sign-in service is unavailable.</span>
        <button mat-button type="button" (click)="session.retry()">Try again</button>
      </div>
    }
    <mat-sidenav-container class="container">
      <mat-sidenav #navigation [mode]="handset() ? 'over' : 'side'" [opened]="!handset()">
        <mat-nav-list>
          @for (entry of entries(); track entry.path) {
            <a
              mat-list-item
              [routerLink]="entry.path"
              routerLinkActive="active-entry"
              [routerLinkActiveOptions]="{ exact: entry.path === '/' }"
              (click)="handset() && navigation.close()"
              ><mat-icon matListItemIcon>{{ entry.icon }}</mat-icon><span matListItemTitle class="label">{{ entry.label }}</span></a
            >
          }
        </mat-nav-list>
      </mat-sidenav>
      <mat-sidenav-content>
        <div class="page">
          <app-breadcrumbs />
          <main class="content">
            <router-outlet />
          </main>
        </div>
        <app-footer />
      </mat-sidenav-content>
    </mat-sidenav-container>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      min-height: 100vh;
    }
    .spacer {
      flex: 1;
    }
    .role {
      font: var(--mat-sys-label-medium);
      padding: 0.25rem 0.75rem;
      border-radius: 1rem;
      background: var(--mat-sys-secondary-container);
      color: var(--mat-sys-on-secondary-container);
      margin-inline-end: 0.5rem;
    }
    .loading {
      height: 4px;
      flex: none;
    }
    .banner {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 0.5rem 1rem;
      background: var(--mat-sys-error-container);
      color: var(--mat-sys-on-error-container);
    }
    .container {
      flex: 1;
    }
    mat-sidenav {
      width: 14rem;
    }
    .active-entry {
      background: var(--mat-sys-secondary-container);
    }
    mat-sidenav-content {
      display: flex;
      flex-direction: column;
    }
    .page {
      flex: 1;
      width: 100%;
      max-width: var(--content-width);
      box-sizing: border-box;
      margin-inline: auto;
      padding: var(--space-4) var(--space-5) var(--space-6);
    }
    app-breadcrumbs {
      display: block;
      margin-block-end: var(--space-4);
    }
    .title {
      min-width: 0;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
      font: var(--mat-sys-title-large);
    }
  `,
})
export class Shell {
  protected readonly session = inject(SessionService);
  protected readonly loading = inject(LoadingService);

  protected readonly handset = toSignal(
    inject(BreakpointObserver)
      .observe(Breakpoints.Handset)
      .pipe(map((state) => state.matches)),
    { initialValue: false },
  );

  protected readonly user = computed(() => {
    const state = this.session.state();
    return state.kind === 'signed-in' ? state.user : null;
  });

  private readonly userTypes = signal<LookupValue[]>([]);

  protected readonly role = computed(() => {
    const user = this.user();
    return user ? (this.userTypes().find((type) => type.code === user.userType)?.name ?? '') : '';
  });

  protected readonly entries = computed(() => entriesFor(this.user()));

  protected readonly title = computed(() => {
    const user = this.user();
    if (user?.userType === 'platform') {
      return 'Backoffice – Platform';
    }

    return user?.tenantName ? `Backoffice – ${user.tenantName}` : 'Backoffice';
  });

  constructor() {
    const lookups = inject(LookupsApi);
    let requested = false;
    effect(() => {
      if (this.user() && !requested) {
        requested = true;
        lookups.values(userTypeList, { background: true }).subscribe({ next: (types) => this.userTypes.set(types), error: () => this.userTypes.set([]) });
      }
    });

    const announcer = inject(LiveAnnouncer);
    effect(() => {
      if (this.loading.visible()) {
        void announcer.announce('Loading', 'polite');
      }
    });

    const dialogs = inject(MatDialog);
    inject(DestroyRef).onDestroy(() => dialogs.closeAll());
  }
}
