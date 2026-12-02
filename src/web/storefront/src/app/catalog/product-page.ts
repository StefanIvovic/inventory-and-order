import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { problemOf } from '../problems';
import { SessionService } from '../session/session.service';
import { CatalogApi, CatalogDetail } from './catalog-api';

type PageState = { kind: 'loading' } | { kind: 'not-available' } | { kind: 'error' } | { kind: 'loaded'; product: CatalogDetail };

@Component({
  selector: 'app-product-page',
  imports: [MatButtonModule, MatProgressBarModule, RouterLink],
  template: `
    @if (!signedIn()) {
      <p>Sign in to see this product.</p>
      <button mat-flat-button type="button" (click)="session.signIn()">Sign in</button>
    } @else {
      @switch (state().kind) {
        @case ('loading') {
          <mat-progress-bar mode="indeterminate" aria-label="Loading the product" />
        }
        @case ('not-available') {
          <p>This product isn't available.</p>
          <a mat-button data-back [routerLink]="listLink()">Back to products</a>
        }
        @case ('error') {
          <p>The product could not be loaded.</p>
          <button mat-button type="button" (click)="start()">Try again</button>
        }
        @case ('loaded') {
          @if (product(); as current) {
            <a mat-button data-back [routerLink]="listLink()">Back to products</a>
            <h1>{{ current.name }}</h1>
            <p data-field="sku">SKU: {{ current.sku }}</p>
            <p class="price" data-field="price">{{ current.price }} {{ current.currency }}</p>
            @if (current.description) {
              <p class="description" data-field="description">{{ current.description }}</p>
            }
          }
        }
      }
    }
  `,
  styles: `
    h1 {
      font: var(--mat-sys-headline-small);
      overflow-wrap: anywhere;
    }
    .price {
      font: var(--mat-sys-title-medium);
    }
    .description {
      white-space: pre-line;
      overflow-wrap: anywhere;
    }
  `,
})
export class ProductPage {
  protected readonly session = inject(SessionService);
  private readonly api = inject(CatalogApi);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';

  protected readonly state = signal<PageState>({ kind: 'loading' });
  protected readonly signedIn = computed(() => this.session.state().kind === 'signed-in');
  protected readonly listLink = computed(() => ['/', this.session.shop, 'products']);
  protected readonly product = computed(() => {
    const state = this.state();
    return state.kind === 'loaded' ? state.product : null;
  });

  constructor() {
    if (this.signedIn()) {
      this.start();
    }
  }

  protected start(): void {
    this.state.set({ kind: 'loading' });
    this.api.get(this.id).subscribe({
      next: (product) => this.state.set({ kind: 'loaded', product }),
      error: (error: unknown) => this.state.set({ kind: problemOf(error)?.status === 404 ? 'not-available' : 'error' }),
    });
  }
}
