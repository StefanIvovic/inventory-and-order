import { TestBed } from '@angular/core/testing';
import { version } from '../../../package.json';
import { AppFooter } from './app-footer';

describe('AppFooter', () => {
  it("shows the shop's name, the app's version and the copyright for this year", () => {
    const fixture = TestBed.createComponent(AppFooter);
    fixture.componentRef.setInput('shop', 'Demo Shop');
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('footer')).not.toBeNull();
    expect(element.textContent).toContain('Demo Shop');
    expect(element.textContent).toContain(`Version ${version}`);
    expect(element.textContent).toContain(`© ${new Date().getFullYear()} Inventory and Order`);
  });
});
