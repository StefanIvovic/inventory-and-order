import { Routes } from '@angular/router';
import { shopMatcher } from './shop';
import { ShopNotFound } from './shop-not-found/shop-not-found';

export const routes: Routes = [
  { matcher: shopMatcher, loadChildren: () => import('./shop.routes').then((shop) => shop.shopRoutes) },
  { path: '**', component: ShopNotFound },
];
