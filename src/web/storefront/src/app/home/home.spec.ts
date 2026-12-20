import { TestBed } from '@angular/core/testing';
import { SessionHarness, customer, loadAs, setUpSession } from '../session/testing/session-harness';
import { textOf } from '../testing/text';
import { Home } from './home';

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

  it('has the page header Home', async () => {
    await loadAs(harness, customer);

    expect(render().querySelector('app-page-header h1')?.textContent?.trim()).toBe('Home');
  });

  it('welcomes a visitor to the shop on a card with a filled Sign in button', async () => {
    await loadAs(harness, null);
    const element = render();

    const card = element.querySelector('mat-card.welcome');
    expect(card?.querySelector('h2')?.textContent?.trim()).toBe('Welcome to demo.');
    expect(card?.textContent).toContain('Sign in to see the products.');
    const button = card?.querySelector<HTMLButtonElement>('button');
    expect(textOf(button)).toBe('Sign in');
    expect(button?.classList.contains('mat-mdc-unelevated-button')).toBe(true);

    button?.click();
    expect(harness.location.assigned).toEqual(['/bff/shop/demo/login?returnUrl=' + encodeURIComponent('/shop/demo/')]);
  });

  it('shows a customer a card for each area', async () => {
    await loadAs(harness, customer);
    const cards = Array.from(render().querySelectorAll('mat-card')).map((card) => ({
      icon: card.querySelector('mat-icon')?.textContent?.trim(),
      name: card.querySelector('h2')?.textContent?.trim(),
      description: card.querySelector('p')?.textContent?.trim(),
      href: card.querySelector('a')?.getAttribute('href'),
    }));

    expect(cards).toEqual([
      { icon: 'storefront', name: 'Products', description: 'Browse the products on sale.', href: '/demo/products' },
      { icon: 'person', name: 'Account', description: 'See your account details.', href: '/demo/account' },
    ]);
  });
});
