import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { WarehouseItem, WarehousesApi } from '../warehouses/warehouses-api';
import { ProductMatch, ProductSearchApi } from './product-search-api';
import { ReceiveDialog } from './receive-dialog';
import { StockApi } from './stock-api';

const receiptsUrl = `${StockApi.url}/receipts`;

function warehouse(code: string, name: string, status = 'active'): WarehouseItem {
  return { id: `w-${code.toLowerCase()}`, code, name, address: 'Somewhere', status, actions: { canEdit: false, canDeactivate: false } };
}

function product(sku: string, name: string): ProductMatch {
  return { id: `p-${sku.toLowerCase()}`, sku, name };
}

describe('ReceiveDialog', () => {
  let harness: SessionHarness;
  let closed: unknown[];
  let keys: number;

  beforeEach(async () => {
    closed = [];
    keys = 0;
    vi.spyOn(crypto, 'randomUUID').mockImplementation(() => `00000000-0000-4000-8000-00000000000${++keys}` as `${string}-${string}-${string}-${string}-${string}`);
    TestBed.overrideProvider(MatDialogRef, { useValue: { close: (value: unknown) => closed.push(value), disableClose: false } });
    harness = setUpSession();
    await loadAs(harness, staffUser);
  });

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(ReceiveDialog);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const settle = async () => {
      for (let tick = 0; tick < 3; tick++) {
        fixture.detectChanges();
        await fixture.whenStable();
      }
    };
    const field = (name: string) => element.querySelector<HTMLInputElement>(`input[data-field="${name}"]`)!;
    const type = async (name: string, value: string) => {
      field(name).value = value;
      field(name).dispatchEvent(new Event('input'));
      field(name).dispatchEvent(new Event('blur'));
      await settle();
    };
    const options = async (name: string) => {
      element.querySelector<HTMLElement>(`mat-select[data-field="${name}"] .mat-mdc-select-trigger`)?.click();
      await settle();
      const texts = Array.from(document.querySelectorAll<HTMLElement>('mat-option')).map((option) => option.textContent?.trim());
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      await settle();
      return texts;
    };
    const pick = async (name: string, text: string) => {
      element.querySelector<HTMLElement>(`mat-select[data-field="${name}"] .mat-mdc-select-trigger`)?.click();
      await settle();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((option) => option.textContent?.trim() === text)?.click();
      await settle();
    };
    const chosen = (name: string) => element.querySelector(`mat-select[data-field="${name}"] .mat-mdc-select-value`)?.textContent?.trim();
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === text);
    const searchProducts = async (text: string, how: 'enter' | 'button' = 'button') => {
      await type('product-search', text);
      if (how === 'enter') {
        field('product-search').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      } else {
        element.querySelector<HTMLButtonElement>('button[aria-label="Search products"]')?.click();
      }

      await settle();
    };
    const errorUnder = (name: string) => field(name).closest('mat-form-field')?.querySelector('mat-error')?.textContent?.trim();
    const topError = () => element.querySelector('[role="alert"]')?.textContent?.trim();
    const save = async () => {
      button('Receive')?.click();
      await settle();
    };
    return { element, settle, field, type, options, pick, chosen, button, searchProducts, errorUnder, topError, save };
  }

  type View = ReturnType<typeof render>;

  function warehousesRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === WarehousesApi.url);
  }

  function productsRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === ProductSearchApi.url);
  }

  async function opened(list = [warehouse('MAIN', 'Main warehouse'), warehouse('OLD', 'Old depot', 'inactive'), warehouse('EAST', 'East hub')]): Promise<View> {
    const view = render();
    warehousesRequest().flush({ items: list, nextCursor: null, actions: { canCreate: false } });
    await view.settle();
    return view;
  }

  async function filled(view: View, quantity = '10'): Promise<void> {
    await view.searchProducts('mug');
    productsRequest().flush({ items: [product('MUG', 'Mug'), product('MUG-2', 'Big mug')], nextCursor: null });
    await view.settle();
    await view.pick('product', 'MUG · Mug');
    await view.pick('warehouse', 'EAST · East hub');
    await view.type('quantity', quantity);
  }

  function receipt(): TestRequest {
    return harness.http.expectOne(receiptsUrl);
  }

  it('searches products with the search icon button', async () => {
    const view = await opened();
    const search = view.element.querySelector('button[aria-label="Search products"]');

    expect(search?.querySelector('mat-icon')?.textContent?.trim()).toBe('search');
    expect(search?.querySelector('svg')).toBeNull();
  });

  it('offers only the active warehouses', async () => {
    const view = await opened();

    expect(view.element.querySelector('h2')?.textContent?.trim()).toBe('Receive stock');
    expect(await view.options('warehouse')).toEqual(['MAIN · Main warehouse', 'EAST · East hub']);
  });

  it('chooses the warehouse when only one is active', async () => {
    const view = await opened([warehouse('MAIN', 'Main warehouse'), warehouse('OLD', 'Old depot', 'inactive')]);

    expect(view.chosen('warehouse')).toBe('MAIN · Main warehouse');
  });

  it('says when there is no active warehouse and cannot be saved', async () => {
    const view = await opened([warehouse('OLD', 'Old depot', 'inactive')]);

    expect(view.element.textContent).toContain('There is no active warehouse to receive into.');
    expect(view.button('Receive')?.disabled).toBe(true);
  });

  it('says when the warehouses cannot be loaded and tries again', async () => {
    const view = render();
    warehousesRequest().flush({}, { status: 500, statusText: 'Error' });
    await view.settle();
    expect(view.element.textContent).toContain('The warehouses could not be loaded.');

    view.button('Try again')?.click();
    warehousesRequest().flush({ items: [warehouse('MAIN', 'Main warehouse')], nextCursor: null, actions: { canCreate: false } });
    await view.settle();

    expect(view.chosen('warehouse')).toBe('MAIN · Main warehouse');
  });

  it("searches Inventory's products only on Enter or the search button, never while typing", async () => {
    const view = await opened();

    await view.type('product-search', 'mu');
    harness.http.expectNone((request) => request.url === ProductSearchApi.url);

    await view.searchProducts(' mug ', 'enter');
    const search = productsRequest();
    expect(Object.fromEntries(search.request.params.keys().map((key) => [key, search.request.params.get(key)]))).toEqual({ size: '10', q: 'mug' });
    search.flush({ items: [product('MUG', 'Mug')], nextCursor: null });
    await view.settle();

    expect(await view.options('product')).toEqual(['MUG · Mug']);
  });

  it('says when no active product matches', async () => {
    const view = await opened();
    await view.searchProducts('zzz');
    productsRequest().flush({ items: [], nextCursor: null });
    await view.settle();

    expect(view.element.textContent).toContain('No active product matches. A product created moments ago can take a few seconds to appear.');
  });

  it('says when products cannot be searched', async () => {
    const view = await opened();
    await view.searchProducts('mug');
    productsRequest().flush({ status: 403, code: 'permission-denied' }, { status: 403, statusText: 'Forbidden' });
    await view.settle();

    expect(view.element.textContent).toContain('Products could not be searched.');
  });

  async function firstPage(): Promise<View> {
    const view = await opened();
    await view.searchProducts('mug');
    productsRequest().flush({ items: [product('MUG', 'Mug'), product('MUG-2', 'Big mug')], nextCursor: 'c2' });
    await view.settle();
    return view;
  }

  it('adds the next page of the same search to the products and keeps the choice', async () => {
    const view = await firstPage();
    await view.pick('product', 'MUG-2 · Big mug');
    await view.type('product-search', 'cup');

    view.button('More products')?.click();
    await view.settle();
    expect(view.button('More products')?.disabled).toBe(true);
    const next = productsRequest();
    expect(next.request.params.get('q')).toBe('mug');
    expect(next.request.params.get('after')).toBe('c2');
    next.flush({ items: [product('MUG-3', 'Tall mug')], nextCursor: null });
    await view.settle();

    expect(view.chosen('product')).toBe('MUG-2 · Big mug');
    expect(await view.options('product')).toEqual(['MUG · Mug', 'MUG-2 · Big mug', 'MUG-3 · Tall mug']);
    expect(view.button('More products')).toBeUndefined();
  });

  it('offers no more products when everything fits on one page', async () => {
    const view = await opened();
    await filled(view);

    expect(view.button('More products')).toBeUndefined();
  });

  it('keeps the products when more cannot be loaded, and tries again', async () => {
    const view = await firstPage();
    view.button('More products')?.click();
    productsRequest().flush({}, { status: 500, statusText: 'Error' });
    await view.settle();

    expect(view.element.textContent).toContain('More products could not be loaded.');
    expect(await view.options('product')).toEqual(['MUG · Mug', 'MUG-2 · Big mug']);

    view.button('Try again')?.click();
    const again = productsRequest();
    expect(again.request.params.get('after')).toBe('c2');
    again.flush({ items: [product('MUG-3', 'Tall mug')], nextCursor: null });
    await view.settle();

    expect(view.element.textContent).not.toContain('More products could not be loaded.');
    expect(await view.options('product')).toEqual(['MUG · Mug', 'MUG-2 · Big mug', 'MUG-3 · Tall mug']);
  });

  it('drops a page still loading when a new search starts', async () => {
    const view = await firstPage();
    view.button('More products')?.click();
    const stale = productsRequest();

    await view.searchProducts('cup');
    expect(stale.cancelled).toBe(true);
    productsRequest().flush({ items: [product('CUP', 'Cup'), product('CUP-2', 'Big cup')], nextCursor: 'c9' });
    await view.settle();

    expect(await view.options('product')).toEqual(['CUP · Cup', 'CUP-2 · Big cup']);
    expect(view.button('More products')?.disabled).toBe(false);
  });

  it.each([
    ['', 'Enter a whole number above zero.'],
    ['0', 'Enter a whole number above zero.'],
    ['-3', 'Enter a whole number above zero.'],
    ['2.5', 'Enter a whole number above zero.'],
    ['abc', 'Enter a whole number above zero.'],
  ])('checks the quantity %j before sending', async (quantity, message) => {
    const view = await opened();
    await filled(view, quantity);

    expect(view.errorUnder('quantity')).toBe(message);
    expect(view.button('Receive')?.disabled).toBe(true);
  });

  it('cannot be saved until a product is chosen', async () => {
    const view = await opened();
    await view.pick('warehouse', 'EAST · East hub');
    await view.type('quantity', '4');

    expect(view.button('Receive')?.disabled).toBe(true);
  });

  it('receives with a new idempotency key and closes with what was received', async () => {
    const view = await opened();
    await filled(view, ' 10 ');
    await view.save();

    const request = receipt();
    expect(request.request.body).toEqual({ productId: 'p-mug', warehouseId: 'w-east', quantity: 10 });
    expect(request.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000001');
    request.flush({ entryId: 'e-1', onHand: 25 }, { status: 201, statusText: 'Created' });
    await view.settle();

    expect(closed).toEqual([{ sku: 'MUG', warehouseCode: 'EAST', quantity: 10, onHand: 25 }]);
  });

  it('reuses the key when the same receipt is tried again, and takes a new one when it changes', async () => {
    const view = await opened();
    await filled(view);
    await view.save();
    receipt().flush({}, { status: 500, statusText: 'Error' });
    await view.settle();
    expect(view.topError()).toBe('The stock could not be received. Please try again.');

    await view.save();
    const again = receipt();
    expect(again.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000001');
    again.error(new ProgressEvent('error'));
    await view.settle();

    await view.type('quantity', '11');
    await view.save();
    const changed = receipt();
    expect(changed.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000002');
    changed.flush({ entryId: 'e-2', onHand: 26 }, { status: 201, statusText: 'Created' });
    await view.settle();

    expect(closed).toEqual([{ sku: 'MUG', warehouseCode: 'EAST', quantity: 11, onHand: 26 }]);
  });

  it.each([
    [404, 'not-found', 'The requested product was not found.'],
    [422, 'product-archived', 'The product is archived.'],
    [409, 'warehouse-inactive', 'The warehouse is inactive.'],
  ])('shows a %i %s answer with the service message at the top', async (status, code, detail) => {
    const view = await opened();
    await filled(view);
    await view.save();

    receipt().flush({ status, code, detail }, { status, statusText: 'Refused' });
    await view.settle();

    expect(view.topError()).toBe(detail);
    expect(closed).toEqual([]);
  });

  it('shows a quantity error from the service under the quantity and others at the top', async () => {
    const view = await opened();
    await filled(view);
    await view.save();

    receipt().flush(
      { code: 'validation-failed', errors: { quantity: ['Too large.'], warehouseId: ['Unknown warehouse.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    await view.settle();

    expect(view.errorUnder('quantity')).toBe('Too large.');
    expect(view.topError()).toBe('Unknown warehouse.');
  });
});
