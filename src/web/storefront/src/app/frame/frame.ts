import { BreakpointObserver, Breakpoints } from '@angular/cdk/layout';
import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterOutlet } from '@angular/router';
import { map } from 'rxjs';
import { AppFooter } from '../layout/app-footer';
import { Breadcrumbs } from '../layout/breadcrumbs';
import { accountEntry, homeEntry, productsEntry, shopLink } from '../navigation';
import { SessionService } from '../session/session.service';
import { signInErrorMessage } from '../session/sign-in-errors';
import { ThemeMenu } from '../theme/theme-menu';

@Component({
  selector: 'app-frame',
  imports: [MatToolbarModule, MatButtonModule, MatIconModule, MatMenuModule, MatTooltipModule, RouterOutlet, RouterLink, Breadcrumbs, AppFooter, ThemeMenu],
  template: `
    <mat-toolbar>
      @if (handset()) {
        <button matIconButton type="button" aria-label="Menu" matTooltip="Menu" [matMenuTriggerFor]="navigation">
          <mat-icon>menu</mat-icon>
        </button>
        <mat-menu #navigation="matMenu">
          <a mat-menu-item data-nav="products" [routerLink]="productsLink"><mat-icon>{{ products.icon }}</mat-icon><span>{{ products.label }}</span></a>
        </mat-menu>
      }
      <a class="title" [routerLink]="homeLink" [attr.title]="title()">{{ title() }}</a>
      @if (!handset()) {
        <a matButton class="nav" data-nav="products" [routerLink]="productsLink"><mat-icon>{{ products.icon }}</mat-icon><span class="label">{{ products.label }}</span></a>
      }
      <span class="spacer"></span>
      <app-theme-menu />
      @if (user(); as current) {
        @if (handset()) {
          <button matIconButton type="button" aria-label="Account menu" [matTooltip]="current.email ?? current.userId" [matMenuTriggerFor]="menu">
            <mat-icon>account_circle</mat-icon>
          </button>
        } @else {
          <button mat-button type="button" aria-label="Account menu" [matMenuTriggerFor]="menu">
            {{ current.email ?? current.userId }}
          </button>
        }
        <mat-menu #menu="matMenu">
          <a mat-menu-item [routerLink]="accountLink">Account</a>
          <button mat-menu-item type="button" (click)="session.signOut()">Sign out</button>
        </mat-menu>
      } @else {
        <button mat-flat-button type="button" data-action="sign-in" (click)="session.signIn()">Sign in</button>
      }
    </mat-toolbar>
    @if (error(); as message) {
      <p class="banner" role="alert">{{ message }}</p>
    }
    @if (session.state().kind === 'unavailable') {
      <div class="banner" role="status">
        <span>The shop is having trouble right now.</span>
        <button mat-button type="button" (click)="reload()">Try again</button>
      </div>
    }
    @if (session.retryNeeded()) {
      <div class="banner" role="status">
        <span>Sign-in service is unavailable.</span>
        <button mat-button type="button" (click)="session.retry()">Try again</button>
      </div>
    }
    <div class="body">
      <div class="page">
        <app-breadcrumbs />
        <main class="content">
          <router-outlet />
        </main>
      </div>
      <app-footer [shop]="title()" />
    </div>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      min-height: 100vh;
    }

    mat-toolbar {
      gap: var(--space-2);
    }

    .title {
      min-width: 0;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
      font: var(--mat-sys-title-large);
      color: inherit;
      text-decoration: none;
      border-radius: var(--space-1);
    }

    .title:focus-visible {
      outline: 2px solid var(--mat-sys-primary);
      outline-offset: 2px;
    }

    .spacer {
      flex: 1;
    }

    .banner {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin: 0;
      padding: var(--space-2) var(--space-4);
      background: var(--mat-sys-error-container);
      color: var(--mat-sys-on-error-container);
    }

    .body {
      flex: 1;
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
  `,
})
export class Frame {
  protected readonly session = inject(SessionService);
  protected readonly products = productsEntry;
  protected readonly homeLink = shopLink(this.session.shop, homeEntry);
  protected readonly productsLink = shopLink(this.session.shop, productsEntry);
  protected readonly accountLink = shopLink(this.session.shop, accountEntry);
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

  protected readonly title = computed(() => this.user()?.tenantName || this.session.shop || '');

  protected readonly error = computed(() => {
    const state = this.session.state();
    return state.kind === 'visitor' && state.error ? signInErrorMessage(state.error) : null;
  });

  protected reload(): void {
    void this.session.load();
  }
}
