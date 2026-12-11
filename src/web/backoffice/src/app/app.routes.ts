import { Routes } from '@angular/router';
import { Home } from './home/home';

export const routes: Routes = [
  { path: '', component: Home },
  { path: 'tenants', loadComponent: () => import('./tenants/tenants-page').then((page) => page.TenantsPage) },
  { path: 'users', loadComponent: () => import('./users/users-page').then((page) => page.UsersPage) },
  { path: 'access', loadComponent: () => import('./access/access-page').then((page) => page.AccessPage) },
  { path: 'roles', loadComponent: () => import('./roles/roles-page').then((page) => page.RolesPage) },
  { path: 'products', loadComponent: () => import('./products/products-page').then((page) => page.ProductsPage) },
  { path: 'warehouses', loadComponent: () => import('./warehouses/warehouses-page').then((page) => page.WarehousesPage) },
  { path: 'stock', loadComponent: () => import('./stock/stock-page').then((page) => page.StockPage) },
  { path: 'currencies', loadComponent: () => import('./currencies/currencies-page').then((page) => page.CurrenciesPage) },
  { path: '**', component: Home },
];
