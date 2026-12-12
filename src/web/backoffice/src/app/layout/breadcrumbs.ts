import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { filter, map } from 'rxjs';
import { allEntries, homeEntry } from '../navigation';
import { BreadcrumbService } from './breadcrumb.service';

interface Crumb {
  label: string;
  path: string | null;
}

@Component({
  selector: 'app-breadcrumbs',
  imports: [RouterLink, MatIconModule],
  template: `
    <nav aria-label="Breadcrumb">
      <ol>
        @for (crumb of crumbs(); track $index; let last = $last) {
          <li>
            @if (last) {
              <span aria-current="page">{{ crumb.label }}</span>
            } @else {
              <a [routerLink]="crumb.path">{{ crumb.label }}</a>
              <mat-icon class="separator">chevron_right</mat-icon>
            }
          </li>
        }
      </ol>
    </nav>
  `,
  styles: `
    ol {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      list-style: none;
      margin: 0;
      padding: 0;
      font: var(--mat-sys-label-large);
      color: var(--mat-sys-on-surface-variant);
    }
    li {
      display: flex;
      align-items: center;
    }
    a {
      color: var(--mat-sys-primary);
      text-decoration: none;
      border-radius: var(--space-1);
    }
    a:hover {
      text-decoration: underline;
    }
    a:focus-visible {
      outline: 2px solid var(--mat-sys-primary);
      outline-offset: 2px;
    }
    [aria-current='page'] {
      color: var(--mat-sys-on-surface);
    }
    .separator {
      font-size: 18px;
      width: 18px;
      height: 18px;
      margin-inline: var(--space-1);
    }
  `,
})
export class Breadcrumbs {
  private readonly router = inject(Router);
  private readonly tab = inject(BreadcrumbService).tab;

  private readonly path = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.currentPath()),
    ),
    { initialValue: this.currentPath() },
  );

  protected readonly crumbs = computed<Crumb[]>(() => {
    const path = this.path();
    const entry = path === '/' ? undefined : allEntries.find((candidate) => candidate.path === path);
    if (!entry) {
      return [{ label: homeEntry.label, path: homeEntry.path }];
    }

    const tab = this.tab();
    return [
      { label: homeEntry.label, path: homeEntry.path },
      { label: entry.label, path: entry.path },
      ...(tab ? [{ label: tab, path: null }] : []),
    ];
  });

  private currentPath(): string {
    const tree = this.router.parseUrl(this.router.url);
    const first = tree.root.children['primary']?.segments[0]?.path;
    return first ? `/${first}` : '/';
  }
}
