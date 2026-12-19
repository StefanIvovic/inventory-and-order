import { MAT_FORM_FIELD_DEFAULT_OPTIONS, MatFormFieldDefaultOptions } from '@angular/material/form-field';
import { Routes } from '@angular/router';
import { Account } from './account/account';
import { Home } from './home/home';

const outlinedFields: MatFormFieldDefaultOptions = { appearance: 'outline', subscriptSizing: 'dynamic' };

export const shopRoutes: Routes = [
  {
    path: '',
    providers: [{ provide: MAT_FORM_FIELD_DEFAULT_OPTIONS, useValue: outlinedFields }],
    children: [
      { path: '', component: Home },
      { path: 'account', component: Account },
      { path: 'products', loadComponent: () => import('./catalog/catalog-page').then((page) => page.CatalogPage) },
      { path: 'products/:id', loadComponent: () => import('./catalog/product-page').then((page) => page.ProductPage) },
      { path: '**', component: Home },
    ],
  },
];
