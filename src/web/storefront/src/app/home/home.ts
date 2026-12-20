import { Component, computed, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { PageHeader } from '../layout/page-header';
import { areaEntries, shopLink } from '../navigation';
import { SessionService } from '../session/session.service';

@Component({
  selector: 'app-home',
  imports: [RouterLink, MatButtonModule, MatCardModule, MatIconModule, PageHeader],
  template: `
    <app-page-header title="Home" />
    @if (signedIn()) {
      <div class="areas">
        @for (area of areas; track area.path) {
          <mat-card appearance="outlined">
            <a [routerLink]="link(area)">
              <mat-icon class="icon">{{ area.icon }}</mat-icon>
              <h2>{{ area.label }}</h2>
              <p>{{ area.description }}</p>
            </a>
          </mat-card>
        }
      </div>
    } @else {
      <mat-card appearance="outlined" class="welcome">
        <h2>Welcome to {{ session.shopName() }}.</h2>
        <p>Sign in to see the products.</p>
        <button matButton="filled" type="button" (click)="session.signIn()"><mat-icon>login</mat-icon>Sign in</button>
      </mat-card>
    }
  `,
  styles: `
    .areas {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
      gap: var(--space-4);
    }

    .areas mat-card {
      transition: border-color 120ms;
    }

    .areas mat-card:hover {
      border-color: var(--mat-sys-primary);
    }

    a {
      display: block;
      height: 100%;
      padding: var(--space-5);
      color: inherit;
      text-decoration: none;
      border-radius: inherit;
    }

    a:focus-visible {
      outline: 2px solid var(--mat-sys-primary);
      outline-offset: -2px;
    }

    .icon {
      color: var(--mat-sys-primary);
      font-size: 32px;
      width: 32px;
      height: 32px;
    }

    h2 {
      margin: var(--space-3) 0 var(--space-1);
      font: var(--mat-sys-title-medium);
      overflow-wrap: anywhere;
    }

    p {
      margin: 0;
      font: var(--mat-sys-body-medium);
      color: var(--mat-sys-on-surface-variant);
    }

    .welcome {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: var(--space-3);
      padding: var(--space-5);
    }

    .welcome h2 {
      margin: 0;
    }
  `,
})
export class Home {
  protected readonly session = inject(SessionService);
  protected readonly areas = areaEntries;
  protected readonly signedIn = computed(() => this.session.state().kind === 'signed-in');

  protected link(area: (typeof areaEntries)[number]): string[] {
    return shopLink(this.session.shop, area);
  }
}
