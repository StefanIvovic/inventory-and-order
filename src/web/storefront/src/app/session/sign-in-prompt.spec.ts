import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SessionHarness, loadAs, setUpSession } from './testing/session-harness';
import { SignInPrompt } from './sign-in-prompt';

@Component({
  imports: [SignInPrompt],
  template: `<app-sign-in-prompt message="Sign in to see the products." />`,
})
class Host {}

describe('SignInPrompt', () => {
  let harness: SessionHarness;

  afterEach(() => harness.http.verify());

  it('says why on an outlined card and signs in with a filled button', async () => {
    harness = setUpSession('/shop/demo/products');
    await loadAs(harness, null);
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    const card = element.querySelector('mat-card');
    expect(card?.classList.contains('mat-mdc-card-outlined')).toBe(true);
    expect(card?.textContent).toContain('Sign in to see the products.');
    const button = card?.querySelector<HTMLButtonElement>('button');
    expect(button?.classList.contains('mat-mdc-unelevated-button')).toBe(true);
    expect(button?.querySelector('mat-icon')?.textContent?.trim()).toBe('login');

    button?.click();
    expect(harness.location.assigned).toEqual(['/bff/shop/demo/login?returnUrl=' + encodeURIComponent('/shop/demo/products')]);
  });
});
