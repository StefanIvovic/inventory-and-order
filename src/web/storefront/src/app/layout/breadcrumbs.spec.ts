import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { BROWSER_LOCATION } from '../session/browser-location';
import { FakeBrowserLocation } from '../session/testing/fake-browser-location';
import { BreadcrumbService } from './breadcrumb.service';
import { Breadcrumbs } from './breadcrumbs';

@Component({ template: '' })
class Blank {}

describe('Breadcrumbs', () => {
  beforeEach(() => {
    const location = new FakeBrowserLocation();
    location.currentPath = '/shop/demo/';
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: 'demo', component: Blank },
          { path: 'demo/products', component: Blank },
          { path: 'demo/products/:id', component: Blank },
          { path: 'demo/account', component: Blank },
          { path: '**', component: Blank },
        ]),
        { provide: BROWSER_LOCATION, useValue: location },
      ],
    });
  });

  async function at(url: string) {
    await TestBed.inject(Router).navigateByUrl(url);
    const fixture = TestBed.createComponent(Breadcrumbs);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const crumbs = () => Array.from(element.querySelectorAll('li')).map((item) => item.textContent?.replace('chevron_right', '').trim());
    const links = () => Array.from(element.querySelectorAll('li a')).map((link) => [link.textContent?.trim(), link.getAttribute('href')]);
    const current = () => element.querySelector('[aria-current="page"]')?.textContent?.trim();
    return { fixture, element, crumbs, links, current };
  }

  it('is a navigation landmark named Breadcrumb', async () => {
    const view = await at('/demo');

    expect(view.element.querySelector('nav')?.getAttribute('aria-label')).toBe('Breadcrumb');
  });

  it('shows only Home on Home, as the current page', async () => {
    const view = await at('/demo');

    expect(view.crumbs()).toEqual(['Home']);
    expect(view.links()).toEqual([]);
    expect(view.current()).toBe('Home');
  });

  it('starts at Home and ends with the page, linking every crumb but the last', async () => {
    const view = await at('/demo/products');

    expect(view.crumbs()).toEqual(['Home', 'Products']);
    expect(view.links()).toEqual([['Home', '/demo']]);
    expect(view.current()).toBe('Products');
  });

  it('shows Account under Home', async () => {
    const view = await at('/demo/account');

    expect(view.crumbs()).toEqual(['Home', 'Account']);
  });

  it("ends with the product's name the product page reports", async () => {
    const view = await at('/demo/products/p-1');
    TestBed.inject(BreadcrumbService).tab.set('Blue mug');
    view.fixture.detectChanges();

    expect(view.crumbs()).toEqual(['Home', 'Products', 'Blue mug']);
    expect(view.links()).toEqual([
      ['Home', '/demo'],
      ['Products', '/demo/products'],
    ]);
    expect(view.current()).toBe('Blue mug');
  });

  it('ignores a name left over on a page that is not a product', async () => {
    TestBed.inject(BreadcrumbService).tab.set('Blue mug');
    const view = await at('/demo/products');

    expect(view.crumbs()).toEqual(['Home', 'Products']);
  });

  it('shows only Home for an address that matches no page', async () => {
    const view = await at('/demo/nowhere');

    expect(view.crumbs()).toEqual(['Home']);
  });

  it('follows navigation', async () => {
    const view = await at('/demo');
    await TestBed.inject(Router).navigateByUrl('/demo/products');
    view.fixture.detectChanges();

    expect(view.crumbs()).toEqual(['Home', 'Products']);
  });
});
