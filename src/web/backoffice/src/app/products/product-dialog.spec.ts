import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatAutocompleteTrigger } from '@angular/material/autocomplete';
import { By } from '@angular/platform-browser';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { CurrenciesApi, CurrencyList } from '../currencies/currencies-api';
import { BACKGROUND } from '../loading/loading.interceptor';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { ProductDialog, ProductDialogData } from './product-dialog';
import { StockApi } from '../stock/stock-api';
import { WarehouseItem, WarehousesApi } from '../warehouses/warehouses-api';
import { ProductDetail, ProductsApi } from './products-api';

const currencies: CurrencyList = {
  items: [
    { code: 'EUR', name: 'Euro', minorUnits: 2, isDefault: false, actions: { canRemove: false, canSetDefault: true } },
    { code: 'USD', name: 'United States dollar', minorUnits: 2, isDefault: true, actions: { canRemove: false, canSetDefault: false } },
  ],
  nextCursor: null,
  defaultCurrency: { code: 'USD', name: 'United States dollar' },
  actions: { canAdd: true },
};

const detail: ProductDetail = {
  id: 'p-1',
  sku: 'MUG',
  name: 'Mug',
  description: 'Big mug',
  price: 7.5,
  currency: 'EUR',
  status: 'active',
  createdAt: '2026-11-30T10:00:00Z',
  updatedAt: '2026-11-30T10:00:00Z',
  actions: { canEdit: true, canArchive: true, canRestore: false },
};

type Field = 'sku' | 'name' | 'description' | 'price' | 'firstQuantity';

describe('ProductDialog', () => {
  let harness: SessionHarness;
  let closed: unknown[];

  async function setUp(data: ProductDialogData) {
    closed = [];
    TestBed.overrideProvider(MatDialogRef, { useValue: { close: (value: unknown) => closed.push(value), disableClose: false } });
    TestBed.overrideProvider(MAT_DIALOG_DATA, { useValue: data });
    harness = setUpSession();
    await loadAs(harness, staffUser);
  }

  afterEach(() => harness.http.verify());

  function currencyPage(match: (params: Record<string, string | null>) => boolean): TestRequest {
    TestBed.tick();
    return harness.http.expectOne(
      (request) => request.url === CurrenciesApi.url && match(Object.fromEntries(request.params.keys().map((key) => [key, request.params.get(key)]))),
    );
  }

  function firstCurrencies(): TestRequest {
    const request = currencyPage((params) => params['size'] === '1');
    expect(request.request.params.keys()).toEqual(['size']);
    return request;
  }

  function answerCurrencyNames(): void {
    for (const request of harness.http.match((candidate) => candidate.url === CurrenciesApi.url && candidate.params.get('size') === '100')) {
      expect(request.request.context.get(BACKGROUND)).toBe(true);
      request.flush(currencies);
    }
  }

  function render() {
    const fixture = TestBed.createComponent(ProductDialog);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const settle = async () => {
      for (let tick = 0; tick < 5; tick++) {
        fixture.detectChanges();
        await new Promise((resolve) => setTimeout(resolve, 0));
        answerCurrencyNames();
      }

      fixture.detectChanges();
    };
    const input = (name: Field) => element.querySelector<HTMLInputElement | HTMLTextAreaElement>(`[data-field="${name}"]`)!;
    const type = (name: Field, value: string) => {
      const field = input(name);
      field.value = value;
      field.dispatchEvent(new Event('input'));
      field.dispatchEvent(new Event('blur'));
    };
    const fill = async (values: Partial<Record<Field, string>>) => {
      const all = { sku: 'MUG', name: 'Mug', description: '', price: '7.5', ...values };
      for (const [name, value] of Object.entries(all)) {
        if (input(name as Field) && !input(name as Field).readOnly) {
          type(name as Field, value);
        }
      }
      await settle();
    };
    const currency = () => element.querySelector<HTMLInputElement>('app-lookup-select[data-field="currency"] input')?.value;
    const currencyOptions = async () => {
      fixture.debugElement.query(By.directive(MatAutocompleteTrigger)).injector.get(MatAutocompleteTrigger).openPanel();
      const page = currencyPage((params) => params['size'] === '50');
      expect(page.request.params.keys()).toEqual(['size']);
      page.flush(currencies);
      await settle();
      return Array.from(document.querySelectorAll<HTMLElement>('mat-option')).map((option) => option.textContent?.trim());
    };
    const pickCurrency = async (text: string) => {
      await currencyOptions();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((option) => option.textContent?.trim() === text)?.click();
      await settle();
    };
    const warehouseOptions = async () => {
      element.querySelector<HTMLElement>('mat-select[data-field="firstWarehouse"] .mat-mdc-select-trigger')?.click();
      await settle();
      const texts = Array.from(document.querySelectorAll<HTMLElement>('mat-option')).map((option) => option.textContent?.trim());
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      await settle();
      return texts;
    };
    const pickWarehouse = async (text: string) => {
      element.querySelector<HTMLElement>('mat-select[data-field="firstWarehouse"] .mat-mdc-select-trigger')?.click();
      await settle();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((option) => option.textContent?.trim() === text)?.click();
      await settle();
    };
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === text);
    const saveButton = () => element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    const save = async () => {
      saveButton().click();
      await settle();
    };
    const errorsUnder = (name: Field) =>
      Array.from(input(name).closest('mat-form-field')?.querySelectorAll('mat-error') ?? []).map((error) => error.textContent?.trim());
    const topError = () => element.querySelector('[role="alert"]')?.textContent?.trim();
    const title = () => element.querySelector('h2')?.textContent?.trim();
    return { element, settle, input, type, fill, currency, currencyOptions, pickCurrency, warehouseOptions, pickWarehouse, button, saveButton, save, errorsUnder, topError, title };
  }

  type View = ReturnType<typeof render>;

  async function opened(data: ProductDialogData = { id: null }) {
    await setUp(data);
    const view = render();
    firstCurrencies().flush(currencies);
    if (data.id) {
      harness.http.expectOne(`${ProductsApi.url}/${data.id}`).flush(detail);
    } else {
      harness.http.expectOne((request) => request.url === StockApi.url).flush({ items: [], nextCursor: null, actions: { canReceive: false } });
    }

    await view.settle();
    return view;
  }

  describe('create', () => {
    it('starts on the default currency and searches the tenant currencies', async () => {
      const view = await opened();

      expect(view.title()).toBe('Create product');
      expect(view.currency()).toBe('USD · United States dollar');
      expect(await view.currencyOptions()).toEqual(['EUR · Euro', 'USD · United States dollar']);

      const input = view.element.querySelector<HTMLInputElement>('app-lookup-select[data-field="currency"] input')!;
      input.value = 'eu';
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      const searched = currencyPage((params) => params['q'] === 'eu');
      expect(searched.request.params.get('size')).toBe('50');
      searched.flush({ ...currencies, items: [currencies.items[0]!] });
      await view.settle();
    });

    it('starts on the first currency when the tenant has no default', async () => {
      await setUp({ id: null });
      const view = render();
      firstCurrencies().flush({ ...currencies, defaultCurrency: null });
      harness.http.expectOne((request) => request.url === StockApi.url).flush({ items: [], nextCursor: null, actions: { canReceive: false } });
      await view.settle();

      expect(view.currency()).toBe('EUR · Euro');
    });

    it('says when the currencies cannot be loaded and tries again', async () => {
      await setUp({ id: null });
      const view = render();
      firstCurrencies().flush({}, { status: 500, statusText: 'Error' });
      harness.http.expectOne((request) => request.url === StockApi.url).flush({ items: [], nextCursor: null, actions: { canReceive: false } });
      await view.settle();

      expect(view.element.textContent).toContain('The product form could not be loaded.');
      Array.from(view.element.querySelectorAll<HTMLButtonElement>('button')).find((button) => button.textContent?.trim() === 'Try again')?.click();
      firstCurrencies().flush(currencies);
      await view.settle();
      expect(view.currency()).toBe('USD · United States dollar');
    });

    it.each([
      ['sku', 'has space', 'Use 1–64 letters, digits, dots, hyphens or underscores.'],
      ['sku', '', 'Required.'],
      ['name', '', 'Required.'],
      ['name', 'x'.repeat(201), 'At most 200 characters.'],
      ['description', 'x'.repeat(2001), 'At most 2000 characters.'],
      ['price', '', 'Required.'],
      ['price', '-1', 'Enter a number of at least 0.'],
      ['price', 'abc', 'Enter a number of at least 0.'],
    ] as [Field, string, string][])('checks %s = %j before sending', async (field, value, message) => {
      const view = await opened();
      await view.fill({ [field]: value });

      expect(view.errorsUnder(field)).toContain(message);
      expect(view.saveButton().disabled).toBe(true);
    });

    it('sends the trimmed fields with the chosen currency and closes with the SKU', async () => {
      const view = await opened();
      await view.fill({ sku: ' MUG-1 ', name: '  Mug ', description: '  ', price: ' 7.50 ' });
      await view.pickCurrency('EUR · Euro');
      await view.save();

      const request = harness.http.expectOne(ProductsApi.url);
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ sku: 'MUG-1', name: 'Mug', description: null, price: 7.5, currency: 'EUR' });
      request.flush({ id: 'p-9' }, { status: 201, statusText: 'Created' });
      await view.settle();

      expect(closed).toEqual([{ sku: 'MUG-1', firstStock: null }]);
    });

    it('shows the service field errors under their fields and the others at the top', async () => {
      const view = await opened();
      await view.fill({});
      await view.save();

      harness.http
        .expectOne(ProductsApi.url)
        .flush(
          { code: 'validation-failed', errors: { price: ['Too many decimals.'], currency: ['Unknown currency.'] } },
          { status: 400, statusText: 'Bad Request' },
        );
      await view.settle();

      expect(view.errorsUnder('price')).toContain('Too many decimals.');
      expect(view.topError()).toContain('Unknown currency.');
      expect(closed).toEqual([]);
    });

    it.each([
      ['product-sku-taken', 'Another product in this tenant already uses this SKU.'],
      ['currency-unavailable', "The currency is no longer in the tenant's list."],
    ])('shows the %s conflict with the service message at the top', async (code, detailText) => {
      const view = await opened();
      await view.fill({});
      await view.save();

      harness.http.expectOne(ProductsApi.url).flush({ status: 409, code, detail: detailText }, { status: 409, statusText: 'Conflict' });
      await view.settle();

      expect(view.topError()).toBe(detailText);
      expect(closed).toEqual([]);
    });

    it('shows a generic message when the service gives none', async () => {
      const view = await opened();
      await view.fill({});
      await view.save();

      harness.http.expectOne(ProductsApi.url).flush({}, { status: 500, statusText: 'Error' });
      await view.settle();

      expect(view.topError()).toBe('The product could not be saved. Please try again.');
    });
  });

  describe('edit', () => {
    it('loads the product and prefills it with its own currency, with the SKU read-only', async () => {
      const view = await opened({ id: 'p-1' });

      expect(view.title()).toBe('Edit product');
      expect(view.input('sku').value).toBe('MUG');
      expect(view.input('sku').readOnly).toBe(true);
      expect(view.input('name').value).toBe('Mug');
      expect(view.input('description').value).toBe('Big mug');
      expect(view.input('price').value).toBe('7.5');
      expect(view.currency()).toBe('EUR · Euro');
    });

    it('sends the changes without the SKU and closes with the SKU', async () => {
      const view = await opened({ id: 'p-1' });
      view.type('price', '8');
      await view.settle();
      await view.save();

      const request = harness.http.expectOne(`${ProductsApi.url}/p-1`);
      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ name: 'Mug', description: 'Big mug', price: 8, currency: 'EUR' });
      request.flush(null, { status: 204, statusText: 'No Content' });
      await view.settle();

      expect(closed).toEqual([{ sku: 'MUG', firstStock: null }]);
    });
  });

  describe('first stock', () => {
    const main: WarehouseItem = { id: 'w-main', code: 'MAIN', name: 'Main warehouse', address: 'Dock', status: 'active', actions: { canEdit: false, canDeactivate: false } };
    const east: WarehouseItem = { ...main, id: 'w-east', code: 'EAST', name: 'East hub' };
    const old: WarehouseItem = { ...main, id: 'w-old', code: 'OLD', name: 'Old depot', status: 'inactive' };
    const receiptsUrl = `${StockApi.url}/receipts`;
    let keys: number;

    beforeEach(() => {
      keys = 0;
      vi.spyOn(crypto, 'randomUUID').mockImplementation(() => `00000000-0000-4000-8000-00000000000${++keys}` as `${string}-${string}-${string}-${string}-${string}`);
    });

    afterEach(() => vi.useRealTimers());

    async function withStock(warehouses: WarehouseItem[] = [main, old, east]) {
      await setUp({ id: null });
      const view = render();
      firstCurrencies().flush(currencies);
      const flag = harness.http.expectOne((request) => request.url === StockApi.url);
      expect(flag.request.params.get('size')).toBe('1');
      expect(flag.request.context.get(BACKGROUND)).toBe(true);
      flag.flush({ items: [], nextCursor: null, actions: { canReceive: true } });
      harness.http.expectOne((request) => request.url === WarehousesApi.url).flush({ items: warehouses, nextCursor: null, actions: { canCreate: false } });
      await view.settle();
      return view;
    }

    async function createProduct(view: View, quantity: string, warehouse?: string) {
      await view.fill({ firstQuantity: quantity });
      if (warehouse) {
        await view.pickWarehouse(warehouse);
      }

      await view.save();
      const created = harness.http.expectOne(ProductsApi.url);
      created.flush({ id: 'p-9' }, { status: 201, statusText: 'Created' });
      await view.settle();
    }

    it.each([
      ['403', () => [{ status: 403, code: 'permission-denied' }, { status: 403, statusText: 'Forbidden' }] as const],
      ['canReceive false', () => [{ items: [], nextCursor: null, actions: { canReceive: false } }, { status: 200, statusText: 'OK' }] as const],
    ])('offers no first stock when Inventory refuses receiving (%s)', async (_, answer) => {
      await setUp({ id: null });
      const view = render();
      firstCurrencies().flush(currencies);
      const [body, init] = answer();
      harness.http.expectOne((request) => request.url === StockApi.url).flush(body, init);
      await view.settle();

      expect(view.element.querySelector('[data-field="firstQuantity"]')).toBeNull();
      harness.http.expectNone((request) => request.url === WarehousesApi.url);
    });

    it('offers no first stock when editing', async () => {
      const view = await opened({ id: 'p-1' });

      expect(view.element.querySelector('[data-field="firstQuantity"]')).toBeNull();
      harness.http.expectNone((request) => request.url === StockApi.url);
    });

    it('offers no first stock when there is no active warehouse', async () => {
      const view = await withStock([old]);

      expect(view.element.querySelector('[data-field="firstQuantity"]')).toBeNull();
    });

    it('offers the active warehouses and leaves the quantity optional', async () => {
      const view = await withStock();

      expect(view.element.textContent).toContain('First stock (optional)');
      expect(await view.warehouseOptions()).toEqual(['MAIN · Main warehouse', 'EAST · East hub']);
      await view.fill({});
      await view.save();
      harness.http.expectOne(ProductsApi.url).flush({ id: 'p-9' }, { status: 201, statusText: 'Created' });
      await view.settle();

      harness.http.expectNone(receiptsUrl);
      expect(closed).toEqual([{ sku: 'MUG', firstStock: null }]);
    });

    it.each(['0', '-1', '2.5', 'abc'])('checks the first quantity %j before sending', async (quantity) => {
      const view = await withStock();
      await view.fill({ firstQuantity: quantity });

      expect(view.errorsUnder('firstQuantity')).toContain('Enter a whole number above zero, or leave it empty.');
      expect(view.saveButton().disabled).toBe(true);
    });

    it('needs a warehouse when a first quantity is given', async () => {
      const view = await withStock();
      await view.fill({ firstQuantity: '5' });

      expect(view.saveButton().disabled).toBe(true);
      await view.pickWarehouse('EAST · East hub');
      expect(view.saveButton().disabled).toBe(false);
    });

    it('creates the product, then receives its first stock with a key, and closes with both', async () => {
      const view = await withStock();
      await createProduct(view, ' 5 ', 'EAST · East hub');

      const receipt = harness.http.expectOne(receiptsUrl);
      expect(receipt.request.body).toEqual({ productId: 'p-9', warehouseId: 'w-east', quantity: 5 });
      expect(receipt.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000001');
      receipt.flush({ entryId: 'e-1', onHand: 5 }, { status: 201, statusText: 'Created' });
      await view.settle();

      expect(closed).toEqual([{ sku: 'MUG', firstStock: { quantity: 5, warehouseCode: 'EAST' } }]);
    });

    it('retries a 404 product every 500 ms with the same key until Inventory knows the product', async () => {
      const view = await withStock();
      await createProduct(view, '5', 'EAST · East hub');
      const notYet = { status: 404, code: 'not-found', detail: 'The requested product was not found.' };
      vi.useFakeTimers({ toFake: ['setTimeout'] });

      harness.http.expectOne(receiptsUrl).flush(notYet, { status: 404, statusText: 'Not Found' });
      await vi.advanceTimersByTimeAsync(499);
      harness.http.expectNone(receiptsUrl);
      await vi.advanceTimersByTimeAsync(1);
      const second = harness.http.expectOne(receiptsUrl);
      expect(second.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000001');
      second.flush({ entryId: 'e-1', onHand: 5 }, { status: 201, statusText: 'Created' });
      vi.useRealTimers();
      await view.settle();

      expect(closed).toEqual([{ sku: 'MUG', firstStock: { quantity: 5, warehouseCode: 'EAST' } }]);
    });

    it('gives up after 5 s, says the product exists without stock, and retries receiving only with the same key', async () => {
      const view = await withStock();
      await createProduct(view, '5', 'EAST · East hub');
      const notYet = { status: 404, code: 'not-found', detail: 'The requested product was not found.' };
      vi.useFakeTimers({ toFake: ['setTimeout'] });

      for (let attempt = 0; attempt < 11; attempt++) {
        harness.http.expectOne(receiptsUrl).flush(notYet, { status: 404, statusText: 'Not Found' });
        await vi.advanceTimersByTimeAsync(500);
      }

      harness.http.expectNone(receiptsUrl);
      vi.useRealTimers();
      await view.settle();
      expect(view.topError()).toBe('The product MUG was created without stock. The requested product was not found.');
      expect(closed).toEqual([]);

      view.button('Retry receiving')?.click();
      await view.settle();
      const retry = harness.http.expectOne(receiptsUrl);
      expect(retry.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000001');
      retry.flush({ entryId: 'e-1', onHand: 5 }, { status: 201, statusText: 'Created' });
      await view.settle();

      harness.http.expectNone(ProductsApi.url);
      expect(closed).toEqual([{ sku: 'MUG', firstStock: { quantity: 5, warehouseCode: 'EAST' } }]);
    });

    it('does not retry other refusals, and Close keeps the product without stock', async () => {
      const view = await withStock();
      await createProduct(view, '5', 'EAST · East hub');

      harness.http
        .expectOne(receiptsUrl)
        .flush({ status: 409, code: 'warehouse-inactive', detail: 'The warehouse is inactive.' }, { status: 409, statusText: 'Conflict' });
      await view.settle();

      expect(view.topError()).toBe('The product MUG was created without stock. The warehouse is inactive.');
      expect(view.saveButton()).toBeNull();
      view.button('Close')?.click();
      await view.settle();

      expect(closed).toEqual([{ sku: 'MUG', firstStock: null }]);
    });
  });
});
