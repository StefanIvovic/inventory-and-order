import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { BreadcrumbService } from './breadcrumb.service';
import { Breadcrumbs } from './breadcrumbs';

@Component({ template: '' })
class Blank {}

describe('Breadcrumbs', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          { path: '', component: Blank },
          { path: 'users', component: Blank },
          { path: 'access', component: Blank },
          { path: '**', component: Blank },
        ]),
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
    const view = await at('/');

    expect(view.element.querySelector('nav')?.getAttribute('aria-label')).toBe('Breadcrumb');
  });

  it('shows only Home on Home, as the current page', async () => {
    const view = await at('/');

    expect(view.crumbs()).toEqual(['Home']);
    expect(view.links()).toEqual([]);
    expect(view.current()).toBe('Home');
  });

  it('starts at Home and ends with the page, linking every crumb but the last', async () => {
    const view = await at('/users');

    expect(view.crumbs()).toEqual(['Home', 'Users']);
    expect(view.links()).toEqual([['Home', '/']]);
    expect(view.current()).toBe('Users');
  });

  it('ends with the tab the page reports', async () => {
    const view = await at('/access?service=inventory');

    TestBed.inject(BreadcrumbService).tab.set('Inventory');
    view.fixture.detectChanges();

    expect(view.crumbs()).toEqual(['Home', 'Access', 'Inventory']);
    expect(view.links()).toEqual([
      ['Home', '/'],
      ['Access', '/access'],
    ]);
    expect(view.current()).toBe('Inventory');
  });

  it('shows only Home for an address that matches no page', async () => {
    const view = await at('/nowhere');

    expect(view.crumbs()).toEqual(['Home']);
  });

  it('follows navigation', async () => {
    const view = await at('/');

    await TestBed.inject(Router).navigateByUrl('/users');
    view.fixture.detectChanges();

    expect(view.crumbs()).toEqual(['Home', 'Users']);
  });
});
