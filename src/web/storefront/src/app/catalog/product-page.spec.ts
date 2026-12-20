import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { BreadcrumbService } from '../layout/breadcrumb.service';
import { SessionHarness, customer, loadAs, setUpSession } from '../session/testing/session-harness';
import { textOf } from '../testing/text';
import { CatalogApi, CatalogDetail } from './catalog-api';
import { ProductPage } from './product-page';

const detail: CatalogDetail = { id: 'p-1', sku: 'MUG', name: 'Big mug', price: 7.5, currency: 'USD', description: 'Holds a lot.\nDishwasher safe.' };

describe('ProductPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    TestBed.overrideProvider(ActivatedRoute, { useValue: { snapshot: { paramMap: convertToParamMap({ id: 'p-1' }) } } });
    harness = setUpSession('/shop/demo/products/p-1');
  });

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(ProductPage);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text);
    const back = () => element.querySelector<HTMLAnchorElement>('a[data-back]');
    return { fixture, element, detect: () => fixture.detectChanges(), button, back };
  }

  function detailRequest() {
    return harness.http.expectOne(`${CatalogApi.url}/p-1`);
  }

  it('asks a visitor to sign in and loads nothing', async () => {
    await loadAs(harness, null);
    const view = render();

    expect(view.element.textContent).toContain('Sign in to see this product.');
    expect(view.button('Sign in')).toBeDefined();
    harness.http.expectNone(() => true);
  });

  it('shows a progress bar, then the product with its description and a way back', async () => {
    await loadAs(harness, customer);
    const view = render();
    expect(view.element.querySelector('mat-progress-bar')).not.toBeNull();

    detailRequest().flush(detail);
    view.detect();

    expect(view.element.querySelector('app-page-header h1')?.textContent?.trim()).toBe('Big mug');
    expect(view.element.querySelector('[data-field="sku"]')?.textContent).toContain('MUG');
    expect(view.element.querySelector('[data-field="price"]')?.textContent?.trim()).toBe('7.5 USD');
    const description = view.element.querySelector<HTMLElement>('[data-field="description"]');
    expect(description?.textContent).toBe('Holds a lot.\nDishwasher safe.');
    expect(getComputedStyle(description!).whiteSpace).toBe('pre-line');
    expect(view.back()?.getAttribute('href')).toBe('/demo/products');
    expect(view.element.querySelector('mat-progress-bar')).toBeNull();
  });

  it('shows no description block when the product has none', async () => {
    await loadAs(harness, customer);
    const view = render();
    detailRequest().flush({ ...detail, description: null });
    view.detect();

    expect(view.element.querySelector('[data-field="description"]')).toBeNull();
    expect(view.element.querySelector('app-page-header h1')?.textContent?.trim()).toBe('Big mug');
  });

  it('says the product is not available when it is gone, without an error', async () => {
    await loadAs(harness, customer);
    const view = render();
    detailRequest().flush({ status: 404, code: 'not-found' }, { status: 404, statusText: 'Not Found' });
    view.detect();

    expect(view.element.textContent).toContain("This product isn't available.");
    expect(view.element.querySelector('[role="alert"]')).toBeNull();
    expect(view.button('Try again')).toBeUndefined();
    expect(view.back()?.getAttribute('href')).toBe('/demo/products');
  });

  it('offers to try again on other failures', async () => {
    await loadAs(harness, customer);
    const view = render();
    detailRequest().flush({}, { status: 500, statusText: 'Error' });
    view.detect();
    expect(view.element.textContent).toContain('The product could not be loaded.');

    view.button('Try again')?.click();
    detailRequest().flush(detail);
    view.detect();
    expect(view.element.querySelector('app-page-header h1')?.textContent?.trim()).toBe('Big mug');
  });

  it('shows the details on a card and names the product in the breadcrumbs until the page closes', async () => {
    await loadAs(harness, customer);
    const view = render();
    const crumb = TestBed.inject(BreadcrumbService).tab;
    expect(view.element.querySelector('mat-card mat-progress-bar')).not.toBeNull();
    expect(view.element.querySelector('app-page-header h1')?.textContent?.trim()).toBe('Product');

    detailRequest().flush(detail);
    view.detect();

    expect(view.element.querySelector('mat-card [data-field="price"]')).not.toBeNull();
    expect(crumb()).toBe('Big mug');
    view.fixture.destroy();
    expect(crumb()).toBeNull();
  });

  it('shows the not-available and error messages inside the card', async () => {
    await loadAs(harness, customer);
    const view = render();
    detailRequest().flush({}, { status: 500, statusText: 'Error' });
    view.detect();

    expect(view.element.querySelector('mat-card')?.textContent).toContain('The product could not be loaded.');
    expect(TestBed.inject(BreadcrumbService).tab()).toBeNull();
  });

  it('asks a visitor to sign in on a card', async () => {
    await loadAs(harness, null);
    const view = render();

    expect(view.element.querySelector('app-sign-in-prompt mat-card')?.textContent).toContain('Sign in to see this product.');
    expect(view.back()).toBeNull();
  });
});
