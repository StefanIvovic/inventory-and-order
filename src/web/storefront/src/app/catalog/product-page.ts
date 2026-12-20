import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { BreadcrumbService } from '../layout/breadcrumb.service';
import { PageHeader } from '../layout/page-header';
import { problemOf } from '../problems';
import { SessionService } from '../session/session.service';
import { SignInPrompt } from '../session/sign-in-prompt';
import { CatalogApi, CatalogDetail } from './catalog-api';

type PageState = { kind: 'loading' } | { kind: 'not-available' } | { kind: 'error' } | { kind: 'loaded'; product: CatalogDetail };

@Component({
  selector: 'app-product-page',
  imports: [MatButtonModule, MatCardModule, MatIconModule, MatProgressBarModule, RouterLink, PageHeader, SignInPrompt],
  template: `
    <app-page-header [title]="heading()">
      @if (signedIn()) {
        <a matButton="outlined" data-back [routerLink]="listLink()"><mat-icon>arrow_back</mat-icon>Back to products</a>
      }
    </app-page-header>
    @if (!signedIn()) {
      <app-sign-in-prompt message="Sign in to see this product." />
    } @else {
      <mat-card appearance="outlined">
        @switch (state().kind) {
          @case ('loading') {
            <div class="state">
              <mat-progress-bar mode="indeterminate" aria-label="Loading the product" />
            </div>
          }
          @case ('not-available') {
            <div class="state"><p>This product isn't available.</p></div>
          }
          @case ('error') {
            <div class="state">
              <p>The product could not be loaded.</p>
              <button matButton="outlined" type="button" (click)="start()"><mat-icon>refresh</mat-icon>Try again</button>
            </div>
          }
          @case ('loaded') {
            @if (product(); as current) {
              <div class="details">
                <p class="price" data-field="price">{{ current.price }} {{ current.currency }}</p>
                <p class="sku" data-field="sku">SKU: {{ current.sku }}</p>
                @if (current.description) {
                  <p class="description" data-field="description">{{ current.description }}</p>
                }
              </div>
            }
          }
        }
      </mat-card>
    }
  `,
  styles: `
    .details {
      display: flex;
      flex-direction: column;
      gap: var(--space-3);
      padding: var(--space-5);
    }

    .details p {
      margin: 0;
    }

    .price {
      font: var(--mat-sys-title-large);
      color: var(--mat-sys-primary);
    }

    .sku {
      font: var(--mat-sys-body-medium);
      color: var(--mat-sys-on-surface-variant);
    }

    .description {
      font: var(--mat-sys-body-large);
      white-space: pre-line;
      overflow-wrap: anywhere;
    }
  `,
})
export class ProductPage {
  protected readonly session = inject(SessionService);
  private readonly api = inject(CatalogApi);
  private readonly crumb = inject(BreadcrumbService).tab;
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';

  protected readonly state = signal<PageState>({ kind: 'loading' });
  protected readonly signedIn = computed(() => this.session.state().kind === 'signed-in');
  protected readonly listLink = computed(() => ['/', this.session.shop, 'products']);
  protected readonly product = computed(() => {
    const state = this.state();
    return state.kind === 'loaded' ? state.product : null;
  });
  protected readonly heading = computed(() => this.product()?.name ?? 'Product');

  constructor() {
    inject(DestroyRef).onDestroy(() => this.crumb.set(null));
    if (this.signedIn()) {
      this.start();
    }
  }

  protected start(): void {
    this.state.set({ kind: 'loading' });
    this.crumb.set(null);
    this.api.get(this.id).subscribe({
      next: (product) => {
        this.state.set({ kind: 'loaded', product });
        this.crumb.set(product.name);
      },
      error: (error: unknown) => this.state.set({ kind: problemOf(error)?.status === 404 ? 'not-available' : 'error' }),
    });
  }
}
