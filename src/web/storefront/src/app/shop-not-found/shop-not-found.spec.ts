import { TestBed } from '@angular/core/testing';
import { ShopNotFound } from './shop-not-found';

describe('ShopNotFound', () => {
  it('says the shop does not exist on an outlined card', () => {
    const fixture = TestBed.createComponent(ShopNotFound);
    fixture.detectChanges();
    const card = (fixture.nativeElement as HTMLElement).querySelector('main mat-card');

    expect(card?.classList.contains('mat-mdc-card-outlined')).toBe(true);
    expect(card?.textContent).toContain("This shop doesn't exist.");
  });
});
