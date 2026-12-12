import { LiveAnnouncer } from '@angular/cdk/a11y';
import { BreakpointObserver, BreakpointState } from '@angular/cdk/layout';
import { HttpClient } from '@angular/common/http';
import { of } from 'rxjs';
import { TestBed } from '@angular/core/testing';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { Component } from '@angular/core';
import { Router } from '@angular/router';
import { LoadingService, loadingDelay } from '../loading/loading.service';
import { LookupsApi } from '../lookups/lookups-api';
import { BACKGROUND } from '../loading/loading.interceptor';
import { Shell } from './shell';

const userTypes = [
  { id: 'c', code: 'customer', name: 'Customer' },
  { id: 'p', code: 'platform', name: 'Platform administrator' },
  { id: 's', code: 'staff', name: 'Staff' },
];

function flushUserTypes(harness: SessionHarness, status = 200): void {
  const request = harness.http.expectOne((candidate) => candidate.url === LookupsApi.valuesUrl('user-type'));
  if (status === 200) {
    request.flush({ items: userTypes, nextCursor: null });
  } else {
    request.flush({}, { status, statusText: 'Error' });
  }
}

@Component({ template: '' })
class Blank {}

describe('Shell', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => harness.http.verify());

  async function render(user = staffUser): Promise<HTMLElement> {
    await loadAs(harness, user);
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    flushUserTypes(harness);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function title(element: HTMLElement): HTMLElement {
    return element.querySelector<HTMLElement>('mat-toolbar .title')!;
  }

  it('says Backoffice and the shop of a staff member', async () => {
    const element = await render();

    expect(title(element).textContent?.trim()).toBe('Backoffice – Demo Shop');
    expect(title(element).getAttribute('title')).toBe('Backoffice – Demo Shop');
  });

  it('says Backoffice – Platform to the platform admin', async () => {
    const element = await render({ ...staffUser, userType: 'platform', tenantId: null, tenantName: null });

    expect(title(element).textContent?.trim()).toBe('Backoffice – Platform');
  });

  it('says Backoffice alone when the session does not name the shop', async () => {
    const element = await render({ ...staffUser, tenantName: null });

    expect(title(element).textContent?.trim()).toBe('Backoffice');
  });

  it('frames the page with breadcrumbs and the footer', async () => {
    const element = await render();

    expect(element.querySelector('app-breadcrumbs nav[aria-label="Breadcrumb"]')).not.toBeNull();
    expect(element.querySelector('app-footer footer')).not.toBeNull();
  });

  it('gives every menu entry its icon', async () => {
    const element = await render();

    const icons = Array.from(element.querySelectorAll('mat-nav-list a mat-icon')).map((icon) => icon.textContent?.trim());
    expect(icons).toEqual(['home', 'group', 'admin_panel_settings', 'inventory_2', 'warehouse', 'inventory', 'payments']);
  });

  it('shows the email and Staff', async () => {
    const element = await render();

    expect(element.textContent).toContain('admin@demo.local');
    expect(element.textContent).toContain('Staff');
  });

  it('loads the user type names in the background', async () => {
    await loadAs(harness, staffUser);
    TestBed.createComponent(Shell).detectChanges();

    const request = harness.http.expectOne((candidate) => candidate.url === LookupsApi.valuesUrl('user-type'));
    expect(request.request.context.get(BACKGROUND)).toBe(true);
    request.flush({ items: userTypes, nextCursor: null });
  });

  it('takes the user type name from the user-type list and shows none when the list fails', async () => {
    await loadAs(harness, staffUser);
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    flushUserTypes(harness, 500);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('.role')).toBeNull();
    expect(element.textContent).not.toContain('staff');
  });

  it('shows Platform administrator for the platform admin', async () => {
    const element = await render({ ...staffUser, userType: 'platform', tenantId: null });

    expect(element.textContent).toContain('Platform administrator');
  });

  it('shows the user id when there is no email', async () => {
    const element = await render({ ...staffUser, email: null });

    expect(element.textContent).toContain('u-1');
  });

  it('offers the theme menu in the top bar', async () => {
    const element = await render();

    expect(element.querySelector('mat-toolbar app-theme-menu button[aria-label="Theme"]')).not.toBeNull();
  });

  it('signs out with the session sign-out address', async () => {
    const element = await render();

    const trigger = element.querySelector<HTMLButtonElement>('[aria-label="User menu"]');
    trigger?.click();
    const signOut = Array.from(document.querySelectorAll<HTMLButtonElement>('button[mat-menu-item]')).find((button) =>
      button.textContent?.includes('Sign out'),
    );
    signOut?.click();

    expect(harness.location.assigned).toEqual(['/bff/backoffice/logout?sid=abc']);
  });

  it('shows the retry banner when Identity is unavailable and retries', async () => {
    const fixture = TestBed.createComponent(Shell);
    await loadAs(harness, staffUser);
    let answer: unknown;
    TestBed.inject(HttpClient).get('/api/identity/users').subscribe((value) => (answer = value));
    harness.http.expectOne('/api/identity/users').flush({ type: 'identity-unavailable' }, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();
    flushUserTypes(harness);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('[role="status"]')?.textContent).toContain('Sign-in service is unavailable.');
    element.querySelector<HTMLButtonElement>('[role="status"] button')?.click();
    harness.http.expectOne('/api/identity/users').flush(['ok']);
    fixture.detectChanges();

    expect(answer).toEqual(['ok']);
    expect(element.querySelector('[role="status"]')).toBeNull();
  });

  function navigationEntries(element: HTMLElement): string[] {
    return Array.from(element.querySelectorAll('mat-nav-list a .label')).map((label) => label.textContent?.trim() ?? '');
  }

  it('shows Home and Tenants to the platform admin', async () => {
    const element = await render({ ...staffUser, userType: 'platform', tenantId: null });

    expect(navigationEntries(element)).toEqual(['Home', 'Tenants']);
  });

  it('shows Home, Users, Access, Products, Warehouses, Stock and Currencies to staff', async () => {
    const element = await render();

    expect(navigationEntries(element)).toEqual(['Home', 'Users', 'Access', 'Products', 'Warehouses', 'Stock', 'Currencies']);
  });

  it('marks the active entry', async () => {
    await loadAs(harness, { ...staffUser, userType: 'platform', tenantId: null });
    const router = TestBed.inject(Router);
    router.resetConfig([
      { path: '', component: Blank },
      { path: 'tenants', component: Blank },
    ]);
    const fixture = TestBed.createComponent(Shell);
    await router.navigateByUrl('/tenants');
    fixture.detectChanges();
    flushUserTypes(harness);
    await fixture.whenStable();
    fixture.detectChanges();

    const active = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('mat-nav-list a.active-entry'));
    expect(active.map((link) => link.querySelector('.label')?.textContent?.trim())).toEqual(['Tenants']);
  });

  it('collapses behind a menu button on narrow windows', async () => {
    TestBed.resetTestingModule();
    TestBed.overrideProvider(BreakpointObserver, {
      useValue: { observe: () => of<BreakpointState>({ matches: true, breakpoints: {} }) },
    });
    harness = setUpSession();
    await loadAs(harness, staffUser);
    const fixture = TestBed.createComponent(Shell);
    fixture.detectChanges();
    flushUserTypes(harness);
    const element = fixture.nativeElement as HTMLElement;

    const sidenav = element.querySelector('mat-sidenav');
    expect(sidenav?.classList.contains('mat-drawer-over')).toBe(true);
    const menu = element.querySelector<HTMLButtonElement>('[aria-label="Menu"]');
    expect(menu?.querySelector('mat-icon')?.textContent?.trim()).toBe('menu');
    expect(sidenav?.classList.contains('mat-drawer-opened')).toBe(false);

    menu?.click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(sidenav?.classList.contains('mat-drawer-opened')).toBe(true);
    const account = element.querySelector<HTMLButtonElement>('[aria-label="User menu"]');
    expect(account?.querySelector('mat-icon')?.textContent?.trim()).toBe('account_circle');
    expect(element.querySelector('mat-toolbar')?.textContent).not.toContain('admin@demo.local');
    expect(element.querySelector('mat-toolbar .role')).toBeNull();
  });

  it('has no menu button on wide windows', async () => {
    const element = await render();

    expect(element.querySelector('[aria-label="Menu"]')).toBeNull();
    expect(element.querySelector('mat-sidenav')?.classList.contains('mat-drawer-opened')).toBe(true);
  });
  describe('loading bar', () => {
    afterEach(() => vi.useRealTimers());

    async function renderWithFakeTimers() {
      TestBed.resetTestingModule();
      vi.useFakeTimers();
      harness = setUpSession();
      const announce = vi.spyOn(TestBed.inject(LiveAnnouncer), 'announce').mockResolvedValue();
      await loadAs(harness, staffUser);
      vi.advanceTimersByTime(0);
      const fixture = TestBed.createComponent(Shell);
      fixture.detectChanges();
      flushUserTypes(harness);
      vi.advanceTimersByTime(loadingDelay);
      fixture.detectChanges();
      return { fixture, element: fixture.nativeElement as HTMLElement, loading: TestBed.inject(LoadingService), announce };
    }

    it('keeps an empty slot directly under the toolbar while nothing runs', async () => {
      const { element, announce } = await renderWithFakeTimers();

      const slot = element.querySelector('.loading');
      expect(slot).not.toBeNull();
      expect(slot?.previousElementSibling?.tagName.toLowerCase()).toBe('mat-toolbar');
      expect(slot?.querySelector('mat-progress-bar')).toBeNull();
      expect(announce).not.toHaveBeenCalled();
    });

    it('shows one bar labelled Loading after the delay and announces it once', async () => {
      const { fixture, element, loading, announce } = await renderWithFakeTimers();

      const end = loading.begin();
      vi.advanceTimersByTime(loadingDelay - 1);
      fixture.detectChanges();
      expect(element.querySelector('mat-progress-bar')).toBeNull();

      vi.advanceTimersByTime(1);
      fixture.detectChanges();
      const bars = element.querySelectorAll('.loading mat-progress-bar');
      expect(bars.length).toBe(1);
      expect(bars[0].getAttribute('aria-label')).toBe('Loading');
      expect(bars[0].getAttribute('mode')).toBe('indeterminate');
      fixture.detectChanges();
      expect(announce).toHaveBeenCalledTimes(1);
      expect(announce).toHaveBeenCalledWith('Loading', 'polite');

      end();
      vi.advanceTimersByTime(0);
      fixture.detectChanges();
      expect(element.querySelector('mat-progress-bar')).toBeNull();
      expect(announce).toHaveBeenCalledTimes(1);
    });

    it('sits above the retry banner', async () => {
      const { fixture, element } = await renderWithFakeTimers();
      TestBed.inject(HttpClient).get('/api/identity/users').subscribe();
      harness.http.expectOne('/api/identity/users').flush({ type: 'identity-unavailable' }, { status: 503, statusText: 'Unavailable' });
      fixture.detectChanges();

      expect(element.querySelector('.loading')?.nextElementSibling?.classList.contains('banner')).toBe(true);
      harness.session.retry();
      harness.http.expectOne('/api/identity/users').flush([]);
    });
  });
});
