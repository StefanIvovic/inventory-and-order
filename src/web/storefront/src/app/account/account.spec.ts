import { TestBed } from '@angular/core/testing';
import { SessionHarness, customer, loadAs, setUpSession } from '../session/testing/session-harness';
import { Account } from './account';

describe('Account', () => {
  let harness: SessionHarness;

  afterEach(() => harness.http.verify());

  function render(): HTMLElement {
    const fixture = TestBed.createComponent(Account);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('shows the email and the shop on a card when signed in', async () => {
    harness = setUpSession('/shop/demo/account');
    await loadAs(harness, customer);
    const element = render();

    expect(element.querySelector('app-page-header h1')?.textContent?.trim()).toBe('Your account');
    const card = element.querySelector('mat-card');
    expect(card?.textContent).toContain('Email: shopper@mail.test');
    expect(card?.textContent).toContain('Shop: Demo Shop');
  });

  it('asks a visitor to sign in on a card and returns to the account page', async () => {
    harness = setUpSession('/shop/demo/account');
    await loadAs(harness, null);
    const element = render();

    expect(element.querySelector('app-sign-in-prompt mat-card')?.textContent).toContain('Sign in to see your account.');
    element.querySelector<HTMLButtonElement>('app-sign-in-prompt button')?.click();
    expect(harness.location.assigned).toEqual(['/bff/shop/demo/login?returnUrl=' + encodeURIComponent('/shop/demo/account')]);
  });
});
