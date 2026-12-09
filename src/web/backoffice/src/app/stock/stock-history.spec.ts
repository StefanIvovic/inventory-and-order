import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { BACKGROUND } from '../loading/loading.interceptor';
import { LookupsApi } from '../lookups/lookups-api';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { inventoryService } from '../warehouses/warehouses-api';
import { StockApi, StockEntry } from './stock-api';
import { StockHistory, StockHistoryData } from './stock-history';

const data: StockHistoryData = { productId: 'p-1', warehouseId: 'w-1', sku: 'MUG', productName: 'Mug', warehouseCode: 'MAIN' };
const entriesUrl = `${StockApi.url}/p-1/w-1/entries`;
const kindsUrl = LookupsApi.valuesUrl('stock-entry-kind', inventoryService);
const reasonsUrl = LookupsApi.valuesUrl('adjustment-reason', inventoryService);
const kinds = [
  { id: 'k1', code: 'received', name: 'Goods in' },
  { id: 'k2', code: 'adjusted', name: 'Correction' },
];
const reasons = [
  { id: 'r1', code: 'damaged', name: 'Broken' },
  { id: 'r2', code: 'lost', name: 'Missing' },
];

function entry(id: string, change: Partial<StockEntry> = {}): StockEntry {
  return { id, at: '2026-12-01T10:00:00Z', kind: 'received', quantity: 5, onHandAfter: 5, userEmail: 'clerk@acme.test', ...change };
}

describe('StockHistory', () => {
  let harness: SessionHarness;

  beforeEach(async () => {
    TestBed.overrideProvider(MatDialogRef, { useValue: { close: () => undefined } });
    TestBed.overrideProvider(MAT_DIALOG_DATA, { useValue: data });
    harness = setUpSession();
    await loadAs(harness, staffUser);
  });

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(StockHistory);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const settle = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    };
    const rows = () =>
      Array.from(element.querySelectorAll('tr[mat-row]')).map((line) => Array.from(line.querySelectorAll('td')).map((cell) => cell.textContent?.trim()));
    const headers = () => Array.from(element.querySelectorAll('th')).map((cell) => cell.textContent?.trim());
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === text);
    return { element, settle, rows, headers, button };
  }

  function entriesRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === entriesUrl);
  }

  function lookups(failKinds = false) {
    const kindList = harness.http.expectOne((request) => request.url === kindsUrl);
    const reasonList = harness.http.expectOne((request) => request.url === reasonsUrl);
    expect(kindList.request.context.get(BACKGROUND)).toBe(true);
    expect(reasonList.request.context.get(BACKGROUND)).toBe(true);
    if (failKinds) {
      kindList.flush({}, { status: 500, statusText: 'Error' });
    } else {
      kindList.flush({ items: kinds, nextCursor: null });
    }

    reasonList.flush({ items: reasons, nextCursor: null });
  }

  it('names the product and the warehouse, then lists the entries newest first with the lookup names', async () => {
    const view = render();
    expect(view.element.querySelector('h2')?.textContent?.trim()).toBe('History of MUG in MAIN');
    expect(view.element.textContent).toContain('Mug');
    expect(view.element.querySelector('mat-progress-bar')).not.toBeNull();
    const page = entriesRequest();
    expect(page.request.params.get('size')).toBe('25');
    expect(page.request.params.has('after')).toBe(false);
    page.flush({
      items: [
        entry('e-3', { kind: 'adjusted', quantity: -2, reason: 'damaged', onHandAfter: 1203, userEmail: null }),
        entry('e-2', { kind: 'adjusted', quantity: 1000, reason: 'lost', onHandAfter: 1205 }),
        entry('e-1', { quantity: 205, onHandAfter: 205 }),
      ],
      nextCursor: null,
    });
    lookups();
    await view.settle();

    expect(view.headers()).toEqual(['When', 'Change', 'Quantity', 'Reason', 'On hand after', 'By']);
    expect(view.rows().map((line) => line.slice(1))).toEqual([
      ['Correction', '-2', 'Broken', '1,203', 'Unknown'],
      ['Correction', '+1,000', 'Missing', '1,205', 'clerk@acme.test'],
      ['Goods in', '+205', '', '205', 'clerk@acme.test'],
    ]);
    expect(view.rows()[0]?.[0]).toMatch(/2026/);
    expect(view.button('Show more')).toBeUndefined();
    expect(view.element.querySelector('mat-progress-bar')).toBeNull();
  });

  it('shows more pages below the first and stops at the last one', async () => {
    const view = render();
    entriesRequest().flush({ items: [entry('e-3'), entry('e-2')], nextCursor: 'c2' });
    lookups();
    await view.settle();

    view.button('Show more')?.click();
    const more = entriesRequest();
    expect(more.request.params.get('after')).toBe('c2');
    more.flush({ items: [entry('e-1')], nextCursor: null });
    await view.settle();

    expect(view.rows().length).toBe(3);
    expect(view.button('Show more')).toBeUndefined();
  });

  it('leaves the names empty when the lookups cannot be loaded', async () => {
    const view = render();
    entriesRequest().flush({ items: [entry('e-1')], nextCursor: null });
    lookups(true);
    await view.settle();

    expect(view.rows()[0]?.[1]).toBe('');
  });

  it('offers to try again when the history cannot be loaded', async () => {
    const view = render();
    entriesRequest().flush({}, { status: 500, statusText: 'Error' });
    lookups();
    await view.settle();
    expect(view.element.textContent).toContain('The history could not be loaded.');

    view.button('Try again')?.click();
    entriesRequest().flush({ items: [entry('e-1')], nextCursor: null });
    await view.settle();

    expect(view.rows().length).toBe(1);
  });

  it('keeps the shown entries and offers to try again when a later page fails', async () => {
    const view = render();
    entriesRequest().flush({ items: [entry('e-2')], nextCursor: 'c2' });
    lookups();
    await view.settle();

    view.button('Show more')?.click();
    entriesRequest().flush({}, { status: 500, statusText: 'Error' });
    await view.settle();

    expect(view.rows().length).toBe(1);
    expect(view.element.textContent).toContain('More entries could not be loaded.');
    view.button('Try again')?.click();
    expect(entriesRequest().request.params.get('after')).toBe('c2');
  });

  it('says when there is no access', async () => {
    const view = render();
    entriesRequest().flush({ status: 403, code: 'permission-denied' }, { status: 403, statusText: 'Forbidden' });
    lookups();
    await view.settle();

    expect(view.element.textContent).toContain("You don't have access to stock history.");
    expect(view.button('Try again')).toBeUndefined();
  });

  it('has a Close button', async () => {
    const view = render();
    entriesRequest().flush({ items: [], nextCursor: null });
    lookups();
    await view.settle();

    expect(view.element.textContent).toContain('No entries yet.');
    expect(view.button('Close')).toBeDefined();
  });
});
