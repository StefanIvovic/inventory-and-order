import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { filter, map } from 'rxjs';
import { areaEntries, homeEntry, productsEntry, shopLink } from '../navigation';
import { SessionService } from '../session/session.service';
import { BreadcrumbService } from './breadcrumb.service';

interface Crumb {
  label: string;
  path: string[] | null;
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
      min-width: 0;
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
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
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
  private readonly shop = inject(SessionService).shop;
  private readonly tab = inject(BreadcrumbService).tab;
  private readonly segments = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.currentSegments()),
    ),
    { initialValue: this.currentSegments() },
  );

  protected readonly crumbs = computed<Crumb[]>(() => {
    const segments = this.segments();
    const [, area, item] = segments;
    const home: Crumb = { label: homeEntry.label, path: shopLink(this.shop, homeEntry) };
    const entry = areaEntries.find((candidate) => candidate.path === area);
    if (!entry || segments.length > (entry === productsEntry ? 3 : 2)) {
      return [home];
    }

    const tab = item === undefined ? null : this.tab();
    return [home, { label: entry.label, path: shopLink(this.shop, entry) }, ...(tab ? [{ label: tab, path: null }] : [])];
  });

  private currentSegments(): string[] {
    const tree = this.router.parseUrl(this.router.url);
    return tree.root.children['primary']?.segments.map((segment) => segment.path) ?? [];
  }
}
