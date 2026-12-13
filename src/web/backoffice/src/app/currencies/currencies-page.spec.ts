import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { CurrenciesApi, CurrencyItem, CurrencyList } from './currencies-api';
import { CurrenciesPage } from './currencies-page';
import { iconOf, isFilled, layoutOf } from '../testing/layout';
import { textOf } from '../testing/text';

const platformAdmin = { ...staffUser, userType: 'platform' as const, tenantId: null };
const forbidden = { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.4', title: 'Forbidden', status: 403, code: 'permission-denied' };
const noActions = { canRemove: false, canSetDefault: false };

function currency(code: string, name: string, change: Partial<CurrencyItem> = {}): CurrencyItem {
  return { code, name, minorUnits: 2, isDefault: false, actions: noActions, ...change };
}

function list(items: CurrencyItem[], canAdd = false, change: Partial<CurrencyList> = {}): CurrencyList {
  return { items, nextCursor: null, defaultCurrency: null, actions: { canAdd }, ...change };
}

describe('CurrenciesPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => harness.http.verify());

  async function render() {
    const fixture = TestBed.createComponent(CurrenciesPage);
    const element = fixture.nativeElement as HTMLElement;
    const detect = async () => {
      for (let turn = 0; turn < 3; turn++) {
        fixture.detectChanges();
        await new Promise((resolve) => setTimeout(resolve));
      }
    };
    await detect();
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text);
    const rows = () =>
      Array.from(element.querySelectorAll('tr[mat-row]')).map((row) => Array.from(row.querySelectorAll('td')).map((cell) => textOf(cell)));
    const rowButtons = (index: number) =>
      Array.from(element.querySelectorAll('tr[mat-row]')[index]?.querySelectorAll<HTMLButtonElement>('button') ?? []).map((candidate) => textOf(candidate));
    const rowButton = (index: number, text: string) =>
      Array.from(element.querySelectorAll('tr[mat-row]')[index]?.querySelectorAll<HTMLButtonElement>('button') ?? []).find((candidate) => textOf(candidate) === text);
    return { element, detect, button, rows, rowButtons, rowButton };
  }

  function listRequest(): TestRequest {
    TestBed.tick();
    return harness.http.expectOne((request) => request.url === CurrenciesApi.url && request.method === 'GET');
  }

  function params(request: TestRequest): Record<string, string | null> {
    return Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]));
  }

  async function loaded(first: CurrencyList) {
    await loadAs(harness, staffUser);
    const view = await render();
    listRequest().flush(first);
    await view.detect();
    return view;
  }

  describe('states', () => {
    it('is not available to the platform admin and asks for nothing', async () => {
      await loadAs(harness, platformAdmin);
      const { element } = await render();

      expect(element.textContent).toContain("This page isn't available to you.");
      harness.http.expectNone(() => true);
    });

    it('shows a progress bar while loading, then each currency with a Default marker', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      expect(view.element.querySelector('mat-progress-bar')).not.toBeNull();

      listRequest().flush(list([currency('EUR', 'Euro', { isDefault: true }), currency('JPY', 'Yen', { minorUnits: 0 })]));
      await view.detect();

      expect(view.rows().map((row) => row.slice(0, 4))).toEqual([
        ['EUR', 'Euro', '2', 'Default'],
        ['JPY', 'Yen', '0', ''],
      ]);
      expect(view.element.querySelector('mat-progress-bar')).toBeNull();
    });

    it('says there is no access on 403', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      listRequest().flush(forbidden, { status: 403, statusText: 'Forbidden' });
      await view.detect();

      expect(view.element.textContent).toContain("You don't have access to currencies.");
      expect(view.button('Try again')).toBeUndefined();
    });

    it('offers to try again when loading fails', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      listRequest().flush({}, { status: 500, statusText: 'Error' });
      await view.detect();
      expect(view.element.textContent).toContain('Currencies could not be loaded.');

      view.button('Try again')?.click();

      TestBed.tick();
      listRequest().flush(list([currency('EUR', 'Euro', { isDefault: true })]));
      await view.detect();
      expect(view.rows().length).toBe(1);
    });
  });

  describe('search and paging', () => {
    it('loads the first page with the total and shows the range', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      const first = listRequest();

      expect(params(first)).toEqual({ size: '25', includeTotal: 'true' });
      first.flush(list([currency('EUR', 'Euro', { isDefault: true }), currency('JPY', 'Yen')], false, { total: 30, nextCursor: 'c2' }));
      await view.detect();
      expect(view.element.querySelector('.range')?.textContent?.trim()).toBe('1–2 of 30 currencies');
      const prefetch = listRequest();
      expect(params(prefetch)).toEqual({ size: '25', after: 'c2' });
      prefetch.flush(list([currency('USD', 'Dollar')]));
    });

    it('searches code or name on Enter and says when nothing matches', async () => {
      const view = await loaded(list([currency('EUR', 'Euro', { isDefault: true })], false, { total: 1 }));
      const input = view.element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;

      expect(input.closest('mat-form-field')?.textContent).toContain('Search code or name');
      input.value = ' zz ';
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      const searched = listRequest();
      expect(params(searched)).toEqual({ size: '25', q: 'zz', includeTotal: 'true' });
      searched.flush(list([], false, { total: 0 }));
      await view.detect();

      expect(view.element.textContent).toContain('No currencies match these filters.');
      view.button('Clear filters')?.click();
      TestBed.tick();
      expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
    });
  });

  describe('actions from flags', () => {
    it.each([
      [true, true],
      [false, false],
    ])('shows Add currency only when allowed (canAdd %s)', async (canAdd, shown) => {
      const view = await loaded(list([currency('EUR', 'Euro', { isDefault: true })], canAdd));

      expect(view.button('Add currency') !== undefined).toBe(shown);
    });

    it('shows Make default and Remove only from each row\'s flags', async () => {
      const view = await loaded(
        list([
          currency('CHF', 'Franc', { actions: { canRemove: true, canSetDefault: true } }),
          currency('EUR', 'Euro', { isDefault: true }),
          currency('USD', 'Dollar', { actions: { canRemove: false, canSetDefault: true } }),
        ]),
      );

      expect([0, 1, 2].map((index) => view.rowButtons(index))).toEqual([['Make default', 'Remove'], [], ['Make default']]);
    });
  });

  describe('add', () => {
    it('opens the dialog, then confirms and reloads', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of('CHF') } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([currency('EUR', 'Euro', { isDefault: true })], true));

      view.button('Add currency')?.click();

      TestBed.tick();

      expect(snack).toHaveBeenCalledWith('CHF added.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it('does not reload when the dialog is cancelled', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(undefined) } as never);
      const view = await loaded(list([currency('EUR', 'Euro', { isDefault: true })], true));

      view.button('Add currency')?.click();

      TestBed.tick();

      harness.http.expectNone((request) => request.url === CurrenciesApi.url);
    });
  });

  describe('make default', () => {
    it('sets the default, then confirms and reloads', async () => {
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([currency('CHF', 'Franc', { actions: { canRemove: false, canSetDefault: true } })]));

      view.rowButton(0, 'Make default')?.click();

      TestBed.tick();
      const request = harness.http.expectOne(CurrenciesApi.defaultUrl);
      expect(request.request.body).toEqual({ currency: 'CHF' });
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(snack).toHaveBeenCalledWith('CHF is now the default currency.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it('shows the service message when refused, then reloads', async () => {
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([currency('CHF', 'Franc', { actions: { canRemove: false, canSetDefault: true } })]));

      view.rowButton(0, 'Make default')?.click();

      TestBed.tick();
      harness.http
        .expectOne(CurrenciesApi.defaultUrl)
        .flush({ status: 400, code: 'validation-failed', detail: 'One or more validation errors occurred.', errors: { currency: ['Not in the list.'] } }, { status: 400, statusText: 'Bad Request' });

      expect(snack).toHaveBeenCalledWith('Not in the list.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });
  });

  describe('remove', () => {
    const removable = { canRemove: true, canSetDefault: false };

    it('asks first and sends nothing when cancelled', async () => {
      const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(false) } as never);
      const view = await loaded(list([currency('USD', 'Dollar', { actions: removable })]));

      view.rowButton(0, 'Remove')?.click();

      TestBed.tick();

      expect(open.mock.calls[0]?.[1]).toEqual({
        data: { title: 'Remove currency', text: 'Remove USD (Dollar) from the currencies products can use?', confirm: 'Remove', destructive: true },
      });
      harness.http.expectNone(() => true);
    });

    it('removes after confirmation, then confirms and reloads', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(true) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([currency('USD', 'Dollar', { actions: removable })]));

      view.rowButton(0, 'Remove')?.click();

      TestBed.tick();
      const request = harness.http.expectOne(`${CurrenciesApi.url}/USD`);
      expect(request.request.method).toBe('DELETE');
      request.flush(null, { status: 204, statusText: 'No Content' });

      expect(snack).toHaveBeenCalledWith('USD removed.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it.each([
      ['currency-in-use', 'The currency is used by at least one product.'],
      ['currency-is-default', "The tenant's default currency cannot be removed."],
    ])('shows the %s refusal with the service message, then reloads', async (code, detail) => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(true) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([currency('USD', 'Dollar', { actions: removable })]));

      view.rowButton(0, 'Remove')?.click();

      TestBed.tick();
      harness.http.expectOne(`${CurrenciesApi.url}/USD`).flush({ status: 409, code, detail }, { status: 409, statusText: 'Conflict' });

      expect(snack).toHaveBeenCalledWith(detail, undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it('falls back to a generic message when the service gives none', async () => {
      vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(true) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await loaded(list([currency('USD', 'Dollar', { actions: removable })]));

      view.rowButton(0, 'Remove')?.click();

      TestBed.tick();
      harness.http.expectOne(`${CurrenciesApi.url}/USD`).flush({}, { status: 500, statusText: 'Error' });

      expect(snack).toHaveBeenCalledWith('The currency could not be changed. Please try again.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });
  });

  describe('layout', () => {
    it('has the title row with Add currency as the filled main action and the list on a card', async () => {
      const view = await loaded(list([currency('USD', 'Dollar', { actions: { canRemove: true, canSetDefault: true } })], true));
      const layout = layoutOf(view.element);

      expect(layout.title).toBe('Currencies');
      expect(textOf(layout.mainAction)).toBe('Add currency');
      expect(iconOf(layout.mainAction)).toBe('add');
      expect(isFilled(layout.mainAction)).toBe(true);
      expect(layout.list?.querySelector('table')).not.toBeNull();
      expect(iconOf(view.rowButton(0, 'Make default'))).toBe('star');
      expect(iconOf(view.rowButton(0, 'Remove'))).toBe('delete');
      expect(view.rowButton(0, 'Remove')?.classList.contains('danger')).toBe(true);
    });

    it('shows loading inside the list card under the title row', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      expect(layoutOf(view.element).title).toBe('Currencies');
      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();
      listRequest().flush(list([]));
    });
  });
});
