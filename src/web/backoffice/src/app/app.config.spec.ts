import { Component, EnvironmentInjector, createEnvironmentInjector, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MatDialog, MatDialogState } from '@angular/material/dialog';
import { MAT_FORM_FIELD_DEFAULT_OPTIONS, MatFormFieldDefaultOptions } from '@angular/material/form-field';
import { MatIconRegistry } from '@angular/material/icon';
import { Route } from '@angular/router';
import { appConfig, materialDefaults } from './app.config';
import { routes } from './app.routes';

@Component({ template: '' })
class FieldOptionsProbe {
  readonly options = inject(MAT_FORM_FIELD_DEFAULT_OPTIONS, { optional: true });
}

async function pagesRoute(): Promise<Route> {
  const [shell] = routes;
  const children = (await shell.loadChildren!()) as Route[];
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

  it('loads every page lazily under one route', async () => {
    expect(routes).toHaveLength(1);
    const pages = await pagesRoute();

    expect(pages.path).toBe('');
    expect(pages.children!.map((route) => route.path)).toEqual([
      '',
      'tenants',
      'users',
      'access',
      'products',
      'warehouses',
      'stock',
      'currencies',
      '**',
    ]);
  });

  it('makes every form field on the pages and in their dialogs outlined, with space for hints only when there is one', async () => {
    const pages = await pagesRoute();
    const injector = createEnvironmentInjector(pages.providers!, TestBed.inject(EnvironmentInjector));
    const expected: MatFormFieldDefaultOptions = { appearance: 'outline', subscriptSizing: 'dynamic' };

    expect(injector.get(MAT_FORM_FIELD_DEFAULT_OPTIONS)).toEqual(expected);
    const dialog = injector.get(MatDialog).open(FieldOptionsProbe);
    expect(dialog.componentInstance.options).toEqual(expected);
    dialog.close();
    injector.destroy();
  });

  it('closes dialogs opened from the pages when every dialog is closed', async () => {
    const pages = await pagesRoute();
    const injector = createEnvironmentInjector(pages.providers!, TestBed.inject(EnvironmentInjector));
    const dialog = injector.get(MatDialog).open(FieldOptionsProbe);

    TestBed.inject(MatDialog).closeAll();

    expect(dialog.getState()).not.toBe(MatDialogState.OPEN);
    injector.destroy();
  });
});
