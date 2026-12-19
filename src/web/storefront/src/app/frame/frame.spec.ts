import { BreakpointObserver, BreakpointState } from '@angular/cdk/layout';
import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { SessionHarness, customer, loadAs, setUpSession } from '../session/testing/session-harness';
import { Frame } from './frame';

describe('Frame', () => {
  let harness: SessionHarness;

  afterEach(() => harness.http.verify());

  function render(): { element: HTMLElement; detect: () => void } {
    const fixture = TestBed.createComponent(Frame);
    fixture.detectChanges();
    return { element: fixture.nativeElement as HTMLElement, detect: () => fixture.detectChanges() };
  }

  it('signs a visitor in with the current page as return path', async () => {
    harness = setUpSession('/shop/demo/some/page');
    await loadAs(harness, null);
    const { element } = render();

    Array.from(element.querySelectorAll<HTMLButtonElement>('mat-toolbar button')).find((button) => button.textContent?.trim() === 'Sign in')?.click();

    expect(harness.location.assigned).toEqual(['/bff/shop/demo/login?returnUrl=' + encodeURIComponent('/shop/demo/some/page')]);
  });

  it('links to the products of the shop for visitors and customers', async () => {
    harness = setUpSession();
    await loadAs(harness, null);
    const visitor = render();
    expect(visitor.element.querySelector<HTMLAnchorElement>('a[data-nav="products"]')?.getAttribute('href')).toBe('/demo/products');
    expect(visitor.element.querySelector('a[data-nav="products"] .label')?.textContent?.trim()).toBe('Products');

    await loadAs(harness, customer);
    const signedIn = render();
    expect(signedIn.element.querySelector<HTMLAnchorElement>('a[data-nav="products"]')?.getAttribute('href')).toBe('/demo/products');
  });

  it('offers the theme menu in the top bar to visitors and customers', async () => {
    harness = setUpSession();
    await loadAs(harness, null);
    expect(render().element.querySelector('mat-toolbar app-theme-menu button[aria-label="Theme"]')).not.toBeNull();

    await loadAs(harness, customer);
    expect(render().element.querySelector('mat-toolbar app-theme-menu button[aria-label="Theme"]')).not.toBeNull();
  });

  it('shows the sign-in error message', async () => {
    harness = setUpSession('/shop/demo/', '?signin-error=access_denied');
    await loadAs(harness, null);
    const { element } = render();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain("This account can't be used in this shop.");
  });

  it('shows the account menu with the email for a customer', async () => {
    harness = setUpSession();
    await loadAs(harness, customer);
    const { element } = render();

    const trigger = element.querySelector<HTMLButtonElement>('[aria-label="Account menu"]');
    expect(trigger?.textContent).toContain('shopper@mail.test');
    expect(element.textContent).not.toContain('Sign in');

    trigger?.click();
    const items = Array.from(document.querySelectorAll<HTMLElement>('[mat-menu-item]')).map((item) => item.textContent?.trim());
    expect(items).toEqual(['Account', 'Sign out']);
  });

  it('shows the user id when there is no email', async () => {
    harness = setUpSession();
    await loadAs(harness, { ...customer, email: null });
    const { element } = render();

    expect(element.querySelector('[aria-label="Account menu"]')?.textContent).toContain('c-1');
  });

  it('signs out with the session sign-out address', async () => {
    harness = setUpSession();
    await loadAs(harness, customer);
    const { element } = render();

    element.querySelector<HTMLButtonElement>('[aria-label="Account menu"]')?.click();
    Array.from(document.querySelectorAll<HTMLButtonElement>('button[mat-menu-item]'))
      .find((item) => item.textContent?.includes('Sign out'))
      ?.click();

    expect(harness.location.assigned).toEqual(['/bff/shop/demo/logout?sid=abc']);
  });

  it('shows the retry banner for identity-unavailable and retries', async () => {
    harness = setUpSession();
    await loadAs(harness, customer);
    const { element, detect } = render();
    let answer: unknown;
    TestBed.inject(HttpClient).get('/api/identity/x').subscribe((value) => (answer = value));
    harness.http.expectOne('/api/identity/x').flush({ type: 'identity-unavailable' }, { status: 503, statusText: 'Unavailable' });
    detect();

    const banner = element.querySelector('[role="status"]');
    expect(banner?.textContent).toContain('Sign-in service is unavailable.');
    banner?.querySelector('button')?.click();
    harness.http.expectOne('/api/identity/x').flush(['ok']);
    detect();

    expect(answer).toEqual(['ok']);
    expect(element.querySelector('[role="status"]')).toBeNull();
  });

  it('turns into the visitor view when an API call answers 401', async () => {
    harness = setUpSession();
    await loadAs(harness, customer);
    const { element, detect } = render();
    TestBed.inject(HttpClient).get('/api/identity/x').subscribe({ error: () => undefined });
    harness.http.expectOne('/api/identity/x').flush({ type: 'session-ended' }, { status: 401, statusText: 'Unauthorized' });
    detect();

    expect(element.querySelector('mat-toolbar')?.textContent).toContain('Sign in');
    expect(element.querySelector('[aria-label="Account menu"]')).toBeNull();
  });

  function title(element: HTMLElement): HTMLElement {
    return element.querySelector<HTMLElement>('mat-toolbar .title')!;
  }

  it("names the customer's shop in the top bar and links it to Home", async () => {
    harness = setUpSession();
    await loadAs(harness, customer);
    const { element } = render();

    expect(title(element).textContent?.trim()).toBe('Demo Shop');
    expect(title(element).getAttribute('title')).toBe('Demo Shop');
    expect(title(element).getAttribute('href')).toBe('/demo');
  });

  it("shows the shop's address name to a visitor", async () => {
    harness = setUpSession();
    await loadAs(harness, null);

    expect(title(render().element).textContent?.trim()).toBe('demo');
  });

  it("shows the shop's address name when the session does not name the shop", async () => {
    harness = setUpSession();
    await loadAs(harness, { ...customer, tenantName: null });

    expect(title(render().element).textContent?.trim()).toBe('demo');
  });

  it('frames the page with breadcrumbs and a footer that names the shop', async () => {
    harness = setUpSession();
    await loadAs(harness, customer);
    const { element } = render();

    expect(element.querySelector('app-breadcrumbs nav[aria-label="Breadcrumb"]')).not.toBeNull();
    expect(element.querySelector('app-footer footer')?.textContent).toContain('Demo Shop');
  });

  it('gives the Products link its icon', async () => {
    harness = setUpSession();
    await loadAs(harness, customer);
    const link = render().element.querySelector('a[data-nav="products"]');

    expect(link?.querySelector('mat-icon')?.textContent?.trim()).toBe('storefront');
  });

  it('signs a visitor in with a filled button', async () => {
    harness = setUpSession();
    await loadAs(harness, null);
    const button = render().element.querySelector('button[data-action="sign-in"]');

    expect(button?.textContent?.trim()).toBe('Sign in');
    expect(button?.classList.contains('mat-mdc-unelevated-button')).toBe(true);
  });

  it('has no menu button on wide windows', async () => {
    harness = setUpSession();
    await loadAs(harness, customer);

    expect(render().element.querySelector('[aria-label="Menu"]')).toBeNull();
  });

  it('moves Products behind a menu button and the account behind an icon on narrow windows', async () => {
    TestBed.overrideProvider(BreakpointObserver, {
      useValue: { observe: () => of<BreakpointState>({ matches: true, breakpoints: {} }) },
    });
    harness = setUpSession();
    await loadAs(harness, customer);
    const { element, detect } = render();

    expect(element.querySelector('mat-toolbar a[data-nav="products"]')).toBeNull();
    const menu = element.querySelector<HTMLButtonElement>('[aria-label="Menu"]');
    expect(menu?.querySelector('mat-icon')?.textContent?.trim()).toBe('menu');
    menu?.click();
    detect();
    expect(document.querySelector<HTMLAnchorElement>('[mat-menu-item][data-nav="products"]')?.getAttribute('href')).toBe('/demo/products');

    const account = element.querySelector<HTMLButtonElement>('[aria-label="Account menu"]');
    expect(account?.querySelector('mat-icon')?.textContent?.trim()).toBe('account_circle');
    expect(element.querySelector('mat-toolbar')?.textContent).not.toContain('shopper@mail.test');
  });
});
