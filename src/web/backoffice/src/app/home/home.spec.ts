import { TestBed } from '@angular/core/testing';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { Home } from './home';

interface Card {
  icon: string | undefined;
  name: string | undefined;
  description: string | undefined;
  href: string | null | undefined;
}

describe('Home', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => harness.http.verify());

  function render(): HTMLElement {
    const fixture = TestBed.createComponent(Home);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function cards(element: HTMLElement): Card[] {
    return Array.from(element.querySelectorAll('mat-card')).map((card) => ({
      icon: card.querySelector('mat-icon')?.textContent?.trim(),
      name: card.querySelector('h2')?.textContent?.trim(),
      description: card.querySelector('p')?.textContent?.trim(),
      href: card.querySelector('a')?.getAttribute('href'),
    }));
  }

  it('has the page header Home', async () => {
    await loadAs(harness, staffUser);

    expect(render().querySelector('app-page-header h1')?.textContent?.trim()).toBe('Home');
  });

  it('shows the platform admin a card for Tenants', async () => {
    await loadAs(harness, { ...staffUser, userType: 'platform', tenantId: null, tenantName: null });

    expect(cards(render())).toEqual([{ icon: 'storefront', name: 'Tenants', description: 'Create and list the shops on the platform.', href: '/tenants' }]);
  });

  it('shows staff a card for every area of the menu', async () => {
    await loadAs(harness, staffUser);

    const shown = cards(render());

    expect(shown.map((card) => [card.icon, card.name, card.href])).toEqual([
      ['group', 'Users', '/users'],
      ['admin_panel_settings', 'Access', '/access'],
      ['inventory_2', 'Products', '/products'],
      ['warehouse', 'Warehouses', '/warehouses'],
      ['inventory', 'Stock', '/stock'],
      ['payments', 'Currencies', '/currencies'],
    ]);
    expect(shown.every((card) => (card.description ?? '').length > 0)).toBe(true);
  });
});
