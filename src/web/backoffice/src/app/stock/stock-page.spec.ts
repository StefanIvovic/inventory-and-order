import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { BACKGROUND } from '../loading/loading.interceptor';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { WarehouseItem, WarehousesApi } from '../warehouses/warehouses-api';
import { StockApi, StockItem, StockList } from './stock-api';
import { AdjustDialog } from './adjust-dialog';
import { ReceiveDialog } from './receive-dialog';
import { StockHistory } from './stock-history';
import { StockPage } from './stock-page';
import { iconOf, isFilled, layoutOf } from '../testing/layout';
import { textOf } from '../testing/text';

const platformAdmin = { ...staffUser, userType: 'platform' as const, tenantId: null };
const forbidden = { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.4', title: 'Forbidden', status: 403, code: 'permission-denied' };

function row(sku: string, change: Partial<StockItem> = {}): StockItem {
  return {
    productId: `p-${sku}`,
    sku,
    productName: `${sku} name`,
    warehouseId: 'w-main',
    warehouseCode: 'MAIN',
    onHand: 5,
    actions: { canAdjust: false },
    ...change,
  };
}

function list(items: StockItem[], change: Partial<StockList> = {}): StockList {
  return { items, nextCursor: null, actions: { canReceive: false }, ...change };
}

function warehouse(code: string, name: string, status = 'active'): WarehouseItem {
  return { id: `w-${code.toLowerCase()}`, code, name, address: 'Somewhere', status, actions: { canEdit: false, canDeactivate: false } };
}

const warehouses = [warehouse('MAIN', 'Main warehouse'), warehouse('OLD', 'Old depot', 'inactive')];

describe('StockPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(StockPage);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const detect = () => fixture.detectChanges();
    const settle = async () => {
      detect();
      await fixture.whenStable();
      detect();
    };
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text);
    const rows = () =>
      Array.from(element.querySelectorAll('tr[mat-row]')).map((line) => Array.from(line.querySelectorAll('td')).map((cell) => textOf(cell)));
    const headers = () => Array.from(element.querySelectorAll('th')).map((cell) => cell.textContent?.trim());
    const range = () => element.querySelector('.range')?.textContent?.trim();
    const options = async (filter: 'size' | 'warehouse') => {
      element.querySelector<HTMLElement>(`mat-select[data-filter="${filter}"] .mat-mdc-select-trigger`)?.click();
      detect();
      await fixture.whenStable();
      const texts = Array.from(document.querySelectorAll<HTMLElement>('mat-option')).map((option) => option.textContent?.trim());
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      detect();
      await fixture.whenStable();
      return texts;
    };
    const pick = async (filter: 'size' | 'warehouse', text: string) => {
      element.querySelector<HTMLElement>(`mat-select[data-filter="${filter}"] .mat-mdc-select-trigger`)?.click();
      detect();
      await fixture.whenStable();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((option) => option.textContent?.trim() === text)?.click();
      detect();
    };
    const chosen = (filter: 'size' | 'warehouse') => element.querySelector(`mat-select[data-filter="${filter}"] .mat-mdc-select-value`)?.textContent?.trim();
    const search = () => element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;
    const type = (text: string) => {
      search().value = text;
      search().dispatchEvent(new Event('input'));
      detect();
    };
    const enter = () => {
      search().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      detect();
    };
    const press = () => {
      element.querySelector<HTMLButtonElement>('button[aria-label="Search stock"]')?.click();
      detect();
    };
    return { fixture, element, detect, settle, button, rows, headers, range, options, pick, chosen, search, type, enter, press };
  }

  type View = ReturnType<typeof render>;

  function listRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === StockApi.url);
  }

  function warehousesRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === WarehousesApi.url);
  }

  function params(request: TestRequest): Record<string, string | null> {
    return Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]));
  }

  async function loaded(first: StockList = list([row('MUG')], { total: 1 }), failWarehouses = false): Promise<View> {
    await loadAs(harness, staffUser);
    const view = render();
    listRequest().flush(first);
    if (failWarehouses) {
      warehousesRequest().flush(forbidden, { status: 403, statusText: 'Forbidden' });
    } else {
      warehousesRequest().flush({ items: warehouses, nextCursor: null, actions: { canCreate: false } });
    }

    await view.settle();
    return view;
  }

  describe('states', () => {
    it('is not available to the platform admin and asks for nothing', async () => {
      await loadAs(harness, platformAdmin);
      const { element } = render();

      expect(element.textContent).toContain("This page isn't available to you.");
      harness.http.expectNone(() => true);
    });

    it('shows a progress bar while the first page loads, then the stock rows with the total', async () => {
      await loadAs(harness, staffUser);
      const view = render();
      expect(view.element.querySelector('mat-progress-bar')).not.toBeNull();
      const page = listRequest();
      const names = warehousesRequest();

      expect(params(page)).toEqual({ size: '25', includeTotal: 'true' });
      expect(page.request.context.get(BACKGROUND)).toBe(false);
      expect(params(names)).toEqual({ status: 'all', size: '100' });
      expect(names.request.context.get(BACKGROUND)).toBe(true);
      page.flush(list([row('LAMP', { productName: 'Desk lamp', onHand: 0 }), row('MUG', { warehouseCode: 'EAST', onHand: 1250 })], { total: 2 }));
      names.flush({ items: warehouses, nextCursor: null, actions: { canCreate: false } });
      await view.settle();

      expect(view.element.querySelector('h1')?.textContent?.trim()).toBe('Stock');
      expect(view.headers()).toEqual(['SKU', 'Product', 'Warehouse', 'On hand', 'Actions']);
      expect(view.rows().map((line) => line.slice(0, 4))).toEqual([
        ['LAMP', 'Desk lamp', 'MAIN', '0'],
        ['MUG', 'MUG name', 'EAST', '1,250'],
      ]);
      expect(view.range()).toBe('1–2 of 2 rows');
      expect(view.element.querySelector('mat-progress-bar')).toBeNull();
    });

    it('says there is no access on 403', async () => {
      await loadAs(harness, staffUser);
      const view = render();
      listRequest().flush(forbidden, { status: 403, statusText: 'Forbidden' });
      warehousesRequest().flush(forbidden, { status: 403, statusText: 'Forbidden' });
      view.detect();

      expect(view.element.textContent).toContain("You don't have access to stock.");
      expect(view.button('Try again')).toBeUndefined();
    });

    it('offers to try again when loading fails', async () => {
      await loadAs(harness, staffUser);
      const view = render();
      listRequest().flush({}, { status: 500, statusText: 'Error' });
      warehousesRequest().flush({ items: warehouses, nextCursor: null, actions: { canCreate: false } });
      view.detect();
      expect(view.element.textContent).toContain('Stock could not be loaded.');

      view.button('Try again')?.click();
      const again = listRequest();
      expect(params(again)).toEqual({ size: '25', includeTotal: 'true' });
      harness.http.expectNone((request) => request.url === WarehousesApi.url);
      again.flush(list([row('MUG')]));
      await view.settle();
      expect(view.rows().length).toBe(1);
    });

    it('says when there is no stock yet', async () => {
      const view = await loaded(list([], { total: 0 }));

      expect(view.element.textContent).toContain('No stock yet.');
    });
  });

  describe('paging', () => {
    it('offers 10, 25 and 50 rows per page and restarts with the total when the size changes', async () => {
      const view = await loaded();

      expect(await view.options('size')).toEqual(['10', '25', '50']);
      await view.pick('size', '10');

      expect(params(listRequest())).toEqual({ size: '10', includeTotal: 'true' });
    });

    it('pages with Next from the prefetched page in the background and Previous from the seen page', async () => {
      const view = await loaded(list([row('A-1'), row('A-2')], { total: 5, nextCursor: 'c2' }));
      const prefetch = listRequest();
      expect(params(prefetch)).toEqual({ size: '25', after: 'c2' });
      expect(prefetch.request.context.get(BACKGROUND)).toBe(true);
      prefetch.flush(list([row('A-3'), row('A-4')], { nextCursor: 'c3' }));
      view.detect();
      expect(view.button('Previous')?.disabled).toBe(true);

      view.button('Next')?.click();
      view.detect();
      expect(view.rows().map((line) => line[0])).toEqual(['A-3', 'A-4']);
      expect(view.range()).toBe('26–27 of 5 rows');
      listRequest().flush(list([row('A-5')]));
      view.detect();

      view.button('Previous')?.click();
      view.detect();
      expect(view.rows().map((line) => line[0])).toEqual(['A-1', 'A-2']);
      harness.http.expectNone((request) => request.url === StockApi.url);
    });

    it('restarts at the first page with the total when the page token is refused', async () => {
      const view = await loaded(list([row('A-1')], { total: 2, nextCursor: 'c2' }));
      listRequest().flush({}, { status: 500, statusText: 'Error' });
      view.detect();

      view.button('Next')?.click();
      listRequest().flush(
        { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.21', title: 'Unprocessable', status: 422, code: 'invalid-cursor' },
        { status: 422, statusText: 'Unprocessable' },
      );

      expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
    });
  });

  describe('search', () => {
    it('sends nothing while typing', async () => {
      const view = await loaded();

      view.type('mu');

      harness.http.expectNone((request) => request.url === StockApi.url);
    });

    it('searches the trimmed text with the total on Enter and on the search button', async () => {
      const view = await loaded();

      view.type('  Mug ');
      view.enter();
      expect(params(listRequest())).toEqual({ size: '25', q: 'Mug', includeTotal: 'true' });

      view.type('lamp');
      view.press();
      expect(params(listRequest())).toEqual({ size: '25', q: 'lamp', includeTotal: 'true' });
    });

    it('says when nothing matches and clears the search and the warehouse', async () => {
      const view = await loaded();
      await view.pick('warehouse', 'MAIN · Main warehouse');
      listRequest().flush(list([row('MUG')], { total: 1 }));
      view.type('zzz');
      view.enter();
      listRequest().flush(list([], { total: 0 }));
      await view.settle();

      expect(view.element.textContent).toContain('No stock matches these filters.');
      expect(view.element.textContent).not.toContain('No stock yet.');
      view.button('Clear filters')?.click();
      await view.settle();

      expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
      expect(view.search().value).toBe('');
      expect(view.chosen('warehouse')).toBe('All warehouses');
    });

    it('accepts at most 200 characters', async () => {
      const view = await loaded();

      expect(view.search().maxLength).toBe(200);
    });
  });

  describe('warehouse filter', () => {
    it("starts at All warehouses and offers every warehouse from Inventory's list, inactive ones too", async () => {
      const view = await loaded();

      expect(view.chosen('warehouse')).toBe('All warehouses');
      expect(await view.options('warehouse')).toEqual(['All warehouses', 'MAIN · Main warehouse', 'OLD · Old depot']);
    });

    it('sends the chosen warehouse from the first page with the total, and none for All warehouses', async () => {
      const view = await loaded(list([row('A-1')], { total: 2, nextCursor: 'c2' }));
      listRequest().flush(list([row('A-2')]));

      await view.pick('warehouse', 'OLD · Old depot');
      const one = listRequest();
      expect(params(one)).toEqual({ size: '25', warehouseId: 'w-old', includeTotal: 'true' });
      one.flush(list([row('A-1')], { total: 1 }));
      await view.settle();

      await view.pick('warehouse', 'All warehouses');
      expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
    });

    it('offers only All warehouses when the warehouses cannot be read', async () => {
      const view = await loaded(list([row('MUG')], { total: 1 }), true);

      expect(await view.options('warehouse')).toEqual(['All warehouses']);
      expect(view.rows().length).toBe(1);
    });
  });

  describe('history', () => {
    it('offers History on every row and opens it for that product and warehouse', async () => {
      const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => ({ subscribe: () => undefined }) } as never);
      const view = await loaded(list([row('LAMP', { productName: 'Desk lamp', warehouseId: 'w-east', warehouseCode: 'EAST' }), row('MUG')]));

      expect(view.rows().map((line) => line[4])).toEqual(['History', 'History']);
      view.button('History')?.click();

      expect(open.mock.calls[0]?.[0]).toBe(StockHistory);
      expect(open.mock.calls[0]?.[1]).toEqual({
        data: { productId: 'p-LAMP', warehouseId: 'w-east', sku: 'LAMP', productName: 'Desk lamp', warehouseCode: 'EAST' },
        width: '56rem',
      });
      harness.http.expectNone((request) => request.url === StockApi.url);
    });
  });

  describe('receive', () => {
    it.each([
      [true, true],
      [false, false],
    ])('shows Receive stock only when allowed (canReceive %s)', async (canReceive, shown) => {
      const view = await loaded(list([row('MUG')], { actions: { canReceive } }));

      expect(view.button('Receive stock') !== undefined).toBe(shown);
    });

    it('opens the receive dialog, then announces the receipt and reloads with the filters kept', async () => {
      const open = vi
        .spyOn(TestBed.inject(MatDialog), 'open')
        .mockReturnValue({ afterClosed: () => of({ sku: 'MUG', warehouseCode: 'EAST', quantity: 1200, onHand: 1250 }) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([row('MUG')], { total: 1, actions: { canReceive: true } }));
      view.type('mu');
      view.enter();
      listRequest().flush(list([row('MUG')], { total: 1, actions: { canReceive: true } }));
      await view.settle();

      view.button('Receive stock')?.click();

      expect(open.mock.calls[0]?.[0]).toBe(ReceiveDialog);
      expect(snack).toHaveBeenCalledWith('Received 1,200 of MUG in EAST. On hand there: 1,250.', undefined, expect.objectContaining({ duration: 5000 }));
      expect(params(listRequest())).toEqual({ size: '25', q: 'mu', includeTotal: 'true' });
    });

    it('reloads nothing when the receive dialog is closed without receiving', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(undefined) } as never);
      const view = await loaded(list([row('MUG')], { total: 1, actions: { canReceive: true } }));

      view.button('Receive stock')?.click();

      harness.http.expectNone((request) => request.url === StockApi.url);
    });
  });

  describe('adjust', () => {
    it('offers Adjust only on rows that allow it', async () => {
      const view = await loaded(list([row('LAMP', { actions: { canAdjust: true } }), row('MUG')]));

      expect(view.rows().map((line) => line[4])).toEqual(['AdjustHistory', 'History']);
    });

    it('opens the adjust dialog for the row, then announces the change and reloads', async () => {
      const open = vi
        .spyOn(TestBed.inject(MatDialog), 'open')
        .mockReturnValue({ afterClosed: () => of({ sku: 'LAMP', warehouseCode: 'EAST', quantity: -3, onHand: 1997 }) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(
        list([row('LAMP', { productName: 'Desk lamp', warehouseId: 'w-east', warehouseCode: 'EAST', onHand: 2000, actions: { canAdjust: true } })], { total: 1 }),
      );

      view.button('Adjust')?.click();

      expect(open.mock.calls[0]?.[0]).toBe(AdjustDialog);
      expect(open.mock.calls[0]?.[1]).toEqual({
        data: { productId: 'p-LAMP', warehouseId: 'w-east', sku: 'LAMP', productName: 'Desk lamp', warehouseCode: 'EAST', onHand: 2000 },
      });
      expect(snack).toHaveBeenCalledWith('Adjusted LAMP in EAST by -3. On hand there: 1,997.', undefined, expect.objectContaining({ duration: 5000 }));
      expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
    });

    it('reloads nothing when the adjust dialog is closed without a change', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(undefined) } as never);
      const view = await loaded(list([row('LAMP', { actions: { canAdjust: true } })], { total: 1 }));

      view.button('Adjust')?.click();

      harness.http.expectNone((request) => request.url === StockApi.url);
    });
  });

  describe('layout', () => {
    it('has the title row with Receive stock as the filled main action, the filters on one card and the list with paging on another', async () => {
      const view = await loaded(list([row('MUG', { actions: { canAdjust: true } })], { total: 1, actions: { canReceive: true } }));
      const layout = layoutOf(view.element);

      expect(layout.title).toBe('Stock');
      expect(textOf(layout.mainAction)).toBe('Receive stock');
      expect(iconOf(layout.mainAction)).toBe('move_to_inbox');
      expect(isFilled(layout.mainAction)).toBe(true);
      expect(layout.filters?.querySelector('[data-filter="q"]')).not.toBeNull();
      expect(layout.filters?.querySelector('mat-select[data-filter="warehouse"]')).not.toBeNull();
      expect(iconOf(view.element.querySelector('button[aria-label="Search stock"]'))).toBe('search');
      expect(layout.list?.querySelector('table')).not.toBeNull();
      expect(layout.list?.querySelector('.paging [data-filter="size"]')).not.toBeNull();
      expect(iconOf(view.button('Adjust'))).toBe('tune');
      expect(iconOf(view.button('History'))).toBe('history');
    });

    it('shows loading and empty states inside the list card under the title row', async () => {
      await loadAs(harness, staffUser);
      const view = render();
      expect(layoutOf(view.element).title).toBe('Stock');
      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();

      listRequest().flush(list([], { total: 0 }));
      warehousesRequest().flush({ items: warehouses, nextCursor: null, actions: { canCreate: false } });
      await view.settle();

      expect(layoutOf(view.element).list?.textContent).toContain('No stock yet.');
    });
  });
});
