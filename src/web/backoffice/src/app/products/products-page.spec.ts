import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatAutocompleteTrigger } from '@angular/material/autocomplete';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { By } from '@angular/platform-browser';
import { of } from 'rxjs';
import { BACKGROUND } from '../loading/loading.interceptor';
import { LookupsApi } from '../lookups/lookups-api';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { ProductItem, ProductList, ProductsApi, productService } from './products-api';
import { ProductsPage } from './products-page';
import { iconOf, isFilled, layoutOf } from '../testing/layout';
import { textOf } from '../testing/text';

const platformAdmin = { ...staffUser, userType: 'platform' as const, tenantId: null };
const statusUrl = LookupsApi.valuesUrl('product-status', productService);
const statuses = [
  { id: 's1', code: 'active', name: 'On sale' },
  { id: 's2', code: 'archived', name: 'Retired' },
];
const forbidden = { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.4', title: 'Forbidden', status: 403, code: 'permission-denied' };

function product(sku: string, change: Partial<ProductItem> = {}): ProductItem {
  return {
    id: `id-${sku}`,
    sku,
    name: `${sku} name`,
    price: 19.9,
    currency: 'EUR',
    status: 'active',
    actions: { canEdit: false, canArchive: false, canRestore: false },
    ...change,
  };
}

function list(items: ProductItem[], change: Partial<ProductList> = {}): ProductList {
  return { items, nextCursor: null, actions: { canCreate: false }, ...change };
}

describe('ProductsPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => {
    harness.http.match((request) => request.url === statusUrl && request.params.has('codes')).forEach((request) => request.flush({ items: [statuses[0]], nextCursor: null }));
    harness.http.verify();
  });

  async function render() {
    const fixture = TestBed.createComponent(ProductsPage);
    const element = fixture.nativeElement as HTMLElement;
    const detect = async () => {
      for (let turn = 0; turn < 3; turn++) {
        fixture.detectChanges();
        await new Promise((resolve) => setTimeout(resolve));
      }
    };
    const settle = detect;
    await detect();
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text);
    const rowButtons = (index: number) =>
      Array.from(element.querySelectorAll('tr[mat-row]')[index]?.querySelectorAll<HTMLButtonElement>('button') ?? []).map((candidate) => textOf(candidate));
    const rows = () =>
      Array.from(element.querySelectorAll('tr[mat-row]')).map((row) => Array.from(row.querySelectorAll('td')).map((cell) => textOf(cell)));
    const range = () => element.querySelector('.range')?.textContent?.trim();
    const status = async (pick?: string, firstOpen = true) => {
      fixture.debugElement.query(By.directive(MatAutocompleteTrigger)).injector.get(MatAutocompleteTrigger).openPanel();
      await detect();
      if (firstOpen) {
        harness.http
          .expectOne((request) => request.url === statusUrl && request.params.get('size') === '50')
          .flush({ items: statuses, nextCursor: null });
      }
      await settle();
      const input = element.querySelector<HTMLInputElement>('app-lookup-select input')!;
      const panel = document.getElementById(input.getAttribute('aria-controls') ?? '');
      const found = Array.from(panel?.querySelectorAll<HTMLElement>('mat-option') ?? []);
      if (pick) {
        found.find((option) => option.textContent?.trim() === pick)?.click();
        await settle();
      }

      return found.map((option) => option.textContent?.trim());
    };
    const statusText = () => element.querySelector<HTMLInputElement>('app-lookup-select input')?.value;
    const search = () => element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;
    const type = async (text: string) => {
      search().value = text;
      search().dispatchEvent(new Event('input'));
      await detect();
    };
    const enter = async () => {
      search().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await detect();
    };
    return { fixture, element, detect, settle, button, rowButtons, rows, range, status, statusText, search, type, enter };
  }

  type View = Awaited<ReturnType<typeof render>>;

  function listRequest(): TestRequest {
    TestBed.tick();
    return harness.http.expectOne((request) => request.url === ProductsApi.url);
  }

  function params(request: TestRequest): Record<string, string | null> {
    return Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]));
  }

  function statusListRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === statusUrl && request.params.get('size') === '200');
  }

  async function flushStart(view: View, first: ProductList, failStatuses = false): Promise<TestRequest> {
    const page = listRequest();
    const names = statusListRequest();
    page.flush(first);
    if (failStatuses) {
      names.flush({}, { status: 500, statusText: 'Error' });
    } else {
      names.flush({ items: statuses, nextCursor: null });
    }

    await view.settle();
    harness.http
      .expectOne((request) => request.url === statusUrl && request.params.getAll('codes')?.join() === 'active')
      .flush({ items: [statuses[0]], nextCursor: null });
    await view.settle();
    return page;
  }

  async function loaded(first: ProductList = list([product('MUG')], { total: 1 })): Promise<View> {
    await loadAs(harness, staffUser);
    const view = await render();
    await flushStart(view, first);
    return view;
  }

  describe('states', () => {
    it('is not available to the platform admin and asks for nothing', async () => {
      await loadAs(harness, platformAdmin);
      const { element } = await render();

      expect(element.textContent).toContain("This page isn't available to you.");
      harness.http.expectNone(() => true);
    });

    it('shows a progress bar while the first page loads, then the active products with the total', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      expect(view.element.querySelector('mat-progress-bar')).not.toBeNull();

      const page = await flushStart(view, list([product('TSHIRT-RED', { name: 'Red T-shirt' }), product('MUG', { status: 'archived', price: 7, currency: 'USD' })], { total: 2 }));

      expect(params(page)).toEqual({ status: 'active', size: '25', includeTotal: 'true' });
      expect(page.request.context.get(BACKGROUND)).toBe(false);
      expect(view.rows().map((row) => row.slice(0, 4))).toEqual([
        ['TSHIRT-RED', 'Red T-shirt', '19.9 EUR', 'On sale'],
        ['MUG', 'MUG name', '7 USD', 'Retired'],
      ]);
      expect(view.range()).toBe('1–2 of 2 products');
      expect(view.element.querySelector('mat-progress-bar')).toBeNull();
    });

    it('loads the status names once, in the background, from Product', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      listRequest();
      const names = statusListRequest();

      expect(names.request.context.get(BACKGROUND)).toBe(true);
      names.flush({ items: statuses, nextCursor: null });
      harness.http.expectNone((request) => request.url === statusUrl && request.params.get('size') === '200');
      await view.detect();
      harness.http.expectOne((request) => request.url === statusUrl && request.params.has('codes')).flush({ items: [statuses[0]], nextCursor: null });
    });

    it('leaves the status cell empty when the status names cannot be loaded', async () => {
      await loadAs(harness, staffUser);
      const view = await render();

      await flushStart(view, list([product('MUG')]), true);

      expect(view.rows()[0]?.[3]).toBe('');
    });

    it('says there is no access on 403', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      listRequest().flush(forbidden, { status: 403, statusText: 'Forbidden' });
      statusListRequest().flush({ items: statuses, nextCursor: null });
      await view.detect();

      expect(view.element.textContent).toContain("You don't have access to products.");
      expect(view.button('Try again')).toBeUndefined();
    });

    it('offers to try again when loading fails', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      listRequest().flush({}, { status: 500, statusText: 'Error' });
      statusListRequest().flush({ items: statuses, nextCursor: null });
      await view.detect();
      expect(view.element.textContent).toContain('Products could not be loaded.');

      view.button('Try again')?.click();

      TestBed.tick();
      const again = listRequest();
      expect(params(again)).toEqual({ status: 'active', size: '25', includeTotal: 'true' });
      harness.http.expectNone((request) => request.url === statusUrl && request.params.get('size') === '200');
      again.flush(list([product('MUG')]));
      await view.settle();
      harness.http.expectOne((request) => request.url === statusUrl && request.params.has('codes')).flush({ items: [statuses[0]], nextCursor: null });
      await view.detect();
      expect(view.rows().length).toBe(1);
    });

    it('says when there are no products yet', async () => {
      const view = await loaded(list([], { total: 0 }));

      expect(view.element.textContent).toContain('No products yet.');
    });
  });

  describe('search', () => {
    it('says when nothing matches and clears the search and the filter', async () => {
      const view = await loaded();
      await view.type('zzz');
      await view.enter();
      listRequest().flush(list([], { total: 0 }));
      await view.detect();

      expect(view.element.textContent).toContain('No products match these filters.');
      expect(view.element.textContent).not.toContain('No products yet.');
      view.button('Clear filters')?.click();
      TestBed.tick();
      await view.detect();

      expect(params(listRequest())).toEqual({ status: 'active', size: '25', includeTotal: 'true' });
      expect(view.search().value).toBe('');
    });

    it('accepts at most 200 characters', async () => {
      const view = await loaded();

      expect(view.search().maxLength).toBe(200);
    });
  });

  describe('status filter', () => {
    it('starts at active, named from Product\'s list, and offers All and the list\'s values only', async () => {
      const view = await loaded();

      expect(view.statusText()).toBe('On sale');
      expect(await view.status()).toEqual(['All', 'On sale', 'Retired']);
    });

    it('sends status=all for All and the chosen code otherwise, from the first page with the total', async () => {
      const view = await loaded(list([product('A-1')], { total: 2, nextCursor: 'c2' }));
      listRequest().flush(list([product('A-2')]));

      await view.status('All');
      const all = listRequest();
      expect(params(all)).toEqual({ status: 'all', size: '25', includeTotal: 'true' });
      all.flush(list([product('A-1')], { total: 1 }));
      await view.settle();

      await view.status('Retired', false);
      expect(params(listRequest())).toEqual({ status: 'archived', size: '25', includeTotal: 'true' });
    });
  });

  describe('create and edit', () => {
    it.each([
      [true, true],
      [false, false],
    ])('shows Create product only when allowed (canCreate %s)', async (canCreate, shown) => {
      const view = await loaded(list([product('MUG')], { actions: { canCreate } }));

      expect(view.button('Create product') !== undefined).toBe(shown);
    });

    it('shows Edit only on rows that allow it', async () => {
      const view = await loaded(list([product('A', { actions: { canEdit: true, canArchive: false, canRestore: false } }), product('B')]));

      expect(view.rowButtons(0)).toEqual(['Edit']);
      expect(view.rowButtons(1)).toEqual([]);
    });

    it('opens the dialog for a new product, then confirms and reloads with the filters kept', async () => {
      const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of({ sku: 'MUG-2', firstStock: null }) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([product('MUG')], { total: 1, actions: { canCreate: true } }));
      await view.type('mu');
      await view.enter();
      listRequest().flush(list([product('MUG')], { total: 1, actions: { canCreate: true } }));
      await view.detect();

      view.button('Create product')?.click();

      TestBed.tick();

      expect(open.mock.calls[0]?.[1]).toEqual({ data: { id: null } });
      expect(snack).toHaveBeenCalledWith('Product MUG-2 saved.', undefined, expect.objectContaining({ duration: 5000 }));
      expect(params(listRequest())).toEqual({ status: 'active', size: '25', q: 'mu', includeTotal: 'true' });
    });

    it('names the first stock when the dialog received it', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of({ sku: 'MUG-2', firstStock: { quantity: 1200, warehouseCode: 'MAIN' } }) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([product('MUG')], { total: 1, actions: { canCreate: true } }));

      view.button('Create product')?.click();

      TestBed.tick();

      expect(snack).toHaveBeenCalledWith('Product MUG-2 saved with 1,200 in MAIN.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it('opens the dialog for the row on Edit and reloads only after a save', async () => {
      const open = vi
        .spyOn(TestBed.inject(MatDialog), 'open')
        .mockReturnValueOnce({ afterClosed: () => of(undefined) } as never)
        .mockReturnValueOnce({ afterClosed: () => of({ sku: 'A', firstStock: null }) } as never);
      const view = await loaded(list([product('A', { actions: { canEdit: true, canArchive: false, canRestore: false } })]));

      view.button('Edit')?.click();

      TestBed.tick();
      expect(open.mock.calls[0]?.[1]).toEqual({ data: { id: 'id-A' } });
      harness.http.expectNone((request) => request.url === ProductsApi.url);

      view.button('Edit')?.click();

      TestBed.tick();
      listRequest();
    });
  });

  describe('archive and restore', () => {
    const archivable = { canEdit: false, canArchive: true, canRestore: false };
    const restorable = { canEdit: false, canArchive: false, canRestore: true };

    it('offers Archive and Restore only from their flags', async () => {
      const view = await loaded(list([product('A', { actions: archivable }), product('B', { status: 'archived', actions: restorable }), product('C')]));

      expect([0, 1, 2].map((index) => view.rowButtons(index))).toEqual([['Archive'], ['Restore'], []]);
    });

    it('asks before archiving and sends nothing when cancelled', async () => {
      const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(false) } as never);
      const view = await loaded(list([product('A', { actions: archivable })]));

      view.button('Archive')?.click();

      TestBed.tick();

      expect(open.mock.calls[0]?.[1]).toEqual({
        data: { title: 'Archive product', text: 'Archive A? You can restore it later.', confirm: 'Archive', destructive: true },
      });
      harness.http.expectNone(() => true);
    });

    it('archives after confirmation, then announces and reloads', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(true) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([product('A', { actions: archivable })]));

      view.button('Archive')?.click();

      TestBed.tick();
      harness.http.expectOne(`${ProductsApi.url}/id-A/archive`).flush(null, { status: 204, statusText: 'No Content' });

      expect(snack).toHaveBeenCalledWith('Product A archived.', undefined, expect.objectContaining({ duration: 5000 }));
      expect(params(listRequest())).toEqual({ status: 'active', size: '25', includeTotal: 'true' });
    });

    it('restores without asking, then announces and reloads', async () => {
      const open = vi.spyOn(TestBed.inject(MatDialog), 'open');
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([product('B', { status: 'archived', actions: restorable })]));

      view.button('Restore')?.click();

      TestBed.tick();
      harness.http.expectOne(`${ProductsApi.url}/id-B/restore`).flush(null, { status: 204, statusText: 'No Content' });

      expect(open).not.toHaveBeenCalled();
      expect(snack).toHaveBeenCalledWith('Product B restored.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it('shows the service message for a product that is gone, then reloads', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(true) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([product('A', { actions: archivable })]));

      view.button('Archive')?.click();

      TestBed.tick();
      harness.http
        .expectOne(`${ProductsApi.url}/id-A/archive`)
        .flush({ status: 404, code: 'product', detail: 'The product was not found.' }, { status: 404, statusText: 'Not Found' });

      expect(snack).toHaveBeenCalledWith('The product was not found.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it('falls back to a generic message when the service gives none', async () => {
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([product('B', { status: 'archived', actions: restorable })]));

      view.button('Restore')?.click();

      TestBed.tick();
      harness.http.expectOne(`${ProductsApi.url}/id-B/restore`).flush({}, { status: 500, statusText: 'Error' });

      expect(snack).toHaveBeenCalledWith('The product could not be changed. Please try again.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });
  });

  describe('layout', () => {
    it('has the title row with Create product as the filled main action, the filters on one card and the list with paging on another', async () => {
      const view = await loaded(list([product('MUG', { actions: { canEdit: true, canArchive: true, canRestore: true } })], { total: 1, actions: { canCreate: true } }));
      const layout = layoutOf(view.element);

      expect(layout.title).toBe('Products');
      expect(textOf(layout.mainAction)).toBe('Create product');
      expect(iconOf(layout.mainAction)).toBe('add');
      expect(isFilled(layout.mainAction)).toBe(true);
      expect(layout.filters?.querySelector('[data-filter="q"]')).not.toBeNull();
      expect(layout.filters?.querySelector('app-lookup-select[data-filter="status"]')).not.toBeNull();
      expect(iconOf(view.element.querySelector('button[aria-label="Search products"]'))).toBe('search');
      expect(layout.list?.querySelector('table')).not.toBeNull();
      expect(layout.list?.querySelector('.paging [data-filter="size"]')).not.toBeNull();
      expect(iconOf(view.button('Previous'))).toBe('chevron_left');
      expect(iconOf(view.button('Next'))).toBe('chevron_right');
      expect(iconOf(view.button('Edit'))).toBe('edit');
      expect(iconOf(view.button('Archive'))).toBe('archive');
      expect(view.button('Archive')?.classList.contains('danger')).toBe(true);
      expect(iconOf(view.button('Restore'))).toBe('unarchive');
    });

    it('shows loading and empty states inside the list card under the title row', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      expect(layoutOf(view.element).title).toBe('Products');
      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();

      await flushStart(view, list([], { total: 0 }));

      expect(layoutOf(view.element).list?.textContent).toContain('No products');
    });
  });
});
