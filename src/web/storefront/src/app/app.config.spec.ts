import { EnvironmentInjector, createEnvironmentInjector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS, MatFormFieldDefaultOptions } from '@angular/material/form-field';
import { MatIconRegistry } from '@angular/material/icon';
import { Route } from '@angular/router';
import { appConfig, materialDefaults } from './app.config';
import { routes } from './app.routes';

async function shopRoute(): Promise<Route> {
  const [shop] = routes;
  const children = (await shop.loadChildren!()) as Route[];
  expect(children).toHaveLength(1);
  return children[0];
}

describe('Material defaults', () => {
  it('draws icons with Material Symbols Outlined', () => {
    TestBed.configureTestingModule({ providers: [materialDefaults] });

    expect(TestBed.inject(MatIconRegistry).getDefaultFontSetClass()).toEqual(['material-symbols-outlined']);
  });

  it('is part of the app configuration', () => {
    expect(appConfig.providers).toContain(materialDefaults);
  });

  it('loads the pages of a shop lazily under one route', async () => {
    const shop = await shopRoute();

    expect(shop.path).toBe('');
    expect(shop.children!.map((route) => route.path)).toEqual(['', 'account', 'products', 'products/:id', '**']);
  });

  it('makes every form field in a shop outlined, with space for hints only when there is one', async () => {
    const shop = await shopRoute();
    const injector = createEnvironmentInjector(shop.providers!, TestBed.inject(EnvironmentInjector));
    const expected: MatFormFieldDefaultOptions = { appearance: 'outline', subscriptSizing: 'dynamic' };

    expect(injector.get(MAT_FORM_FIELD_DEFAULT_OPTIONS)).toEqual(expected);
    injector.destroy();
  });
});
