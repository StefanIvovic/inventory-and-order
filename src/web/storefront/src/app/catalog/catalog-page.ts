import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DataColumn } from '../data-table/column';
import { DataTable } from '../data-table/data-table';
import { PageHeader } from '../layout/page-header';
import { SessionService } from '../session/session.service';
import { SignInPrompt } from '../session/sign-in-prompt';
import { CatalogApi } from './catalog-api';

@Component({
  selector: 'app-catalog-page',
  imports: [RouterLink, PageHeader, DataTable, DataColumn, SignInPrompt],
  template: `
    <app-page-header title="Products" />
    @if (!signedIn()) {
      <app-sign-in-prompt message="Sign in to see the products." />
    } @else {
      <app-data-table
        [source]="source"
        noun="products"
        searchLabel="Search products"
        wideSearch
        [searchMaxLength]="200"
        emptyText="No products match this search."
        noneText="No products yet."
      >
        <ng-template appColumn="sku" header="SKU" let-product>{{ product.sku }}</ng-template>
        <ng-template appColumn="name" header="Name" let-product>
          <a class="name" [routerLink]="['/', session.shop, 'products', product.id]" [title]="product.name">{{ product.name }}</a>
        </ng-template>
        <ng-template appColumn="price" header="Price" let-product>{{ product.price }} {{ product.currency }}</ng-template>
      </app-data-table>
    }
  `,
  styles: `
    .name {
      display: inline-block;
      max-width: 24rem;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
      vertical-align: bottom;
      color: var(--mat-sys-primary);
    }
  `,
})
export class CatalogPage {
  protected readonly session = inject(SessionService);
  protected readonly source = inject(CatalogApi);
  protected readonly signedIn = computed(() => this.session.state().kind === 'signed-in');
}
