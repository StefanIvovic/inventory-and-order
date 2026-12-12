import { Component, computed, inject } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { PageHeader } from '../layout/page-header';
import { entriesFor, homeEntry } from '../navigation';
import { SessionService } from '../session/session.service';

@Component({
  selector: 'app-home',
  imports: [RouterLink, MatCardModule, MatIconModule, PageHeader],
  template: `
    <app-page-header title="Home" />
    <div class="areas">
      @for (area of areas(); track area.path) {
        <mat-card appearance="outlined">
          <a [routerLink]="area.path">
            <mat-icon class="icon">{{ area.icon }}</mat-icon>
            <h2>{{ area.label }}</h2>
            <p>{{ area.description }}</p>
          </a>
        </mat-card>
      }
    </div>
  `,
  styles: `
    .areas {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
      gap: var(--space-4);
    }
    mat-card {
      transition: border-color 120ms;
    }
    mat-card:hover {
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
    }
    p {
      margin: 0;
      font: var(--mat-sys-body-medium);
      color: var(--mat-sys-on-surface-variant);
    }
  `,
})
export class Home {
  private readonly session = inject(SessionService);

  protected readonly areas = computed(() => {
    const state = this.session.state();
    return entriesFor(state.kind === 'signed-in' ? state.user : null).filter((entry) => entry !== homeEntry);
  });
}
