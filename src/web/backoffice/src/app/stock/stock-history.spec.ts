import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { MatAutocompleteTrigger } from '@angular/material/autocomplete';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { BACKGROUND } from '../loading/loading.interceptor';
import { LookupsApi } from '../lookups/lookups-api';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { inventoryService } from '../warehouses/warehouses-api';
import { paramsOf, renderTable } from '../testing/table-view';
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

  async function render() {
    const view = await renderTable(StockHistory);
    const headers = () => Array.from(view.element.querySelectorAll('th')).map((cell) => cell.textContent?.trim());
    const pick = async (index: number, url: string, option: string) => {
      view.fixture.debugElement.queryAll(By.directive(MatAutocompleteTrigger))[index]!.injector.get(MatAutocompleteTrigger).openPanel();
      await view.detect();
      harness.http.expectOne((request) => request.url === url && request.params.get('size') === '50').flush({ items: url === kindsUrl ? kinds : reasons, nextCursor: null });
      await view.detect();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((candidate) => candidate.textContent?.trim() === option)!.click();
      await view.detect();
    };
    return { ...view, headers, pick };
  }

  function entriesRequest(): TestRequest {
    TestBed.tick();
    return harness.http.expectOne((request) => request.url === entriesUrl);
  }

  function lookups(failKinds = false) {
    const kindList = harness.http.expectOne((request) => request.url === kindsUrl && request.params.get('size') === '200');
    const reasonList = harness.http.expectOne((request) => request.url === reasonsUrl && request.params.get('size') === '200');
    expect(kindList.request.context.get(BACKGROUND)).toBe(true);
    expect(reasonList.request.context.get(BACKGROUND)).toBe(true);
    if (failKinds) {
      kindList.flush({}, { status: 500, statusText: 'Error' });
    } else {
      kindList.flush({ items: kinds, nextCursor: null });
    }

    reasonList.flush({ items: reasons, nextCursor: null });
  }

  it('names the product and the warehouse, then lists the entries newest first with the lookup names and the total', async () => {
    const view = await render();
    expect(view.element.querySelector('h2')?.textContent?.trim()).toBe('History of MUG in MAIN');
    expect(view.element.textContent).toContain('Mug');
    expect(view.element.querySelector('mat-progress-bar')?.getAttribute('aria-label')).toBe('Loading the history');
    const page = entriesRequest();
    expect(paramsOf(page)).toEqual({ size: '25', includeTotal: 'true' });
    page.flush({
      items: [
        entry('e-3', { kind: 'adjusted', quantity: -2, reason: 'damaged', onHandAfter: 1203, userEmail: null }),
        entry('e-2', { kind: 'adjusted', quantity: 1000, reason: 'lost', onHandAfter: 1205 }),
        entry('e-1', { quantity: 205, onHandAfter: 205 }),
      ],
      nextCursor: null,
      total: 3,
    });
    lookups();
    await view.detect();

    expect(view.headers()).toEqual(['When', 'Change', 'Quantity', 'Reason', 'On hand after', 'By']);
    expect(view.rows().map((line) => line.slice(1))).toEqual([
      ['Correction', '-2', 'Broken', '1,203', 'Unknown'],
      ['Correction', '+1,000', 'Missing', '1,205', 'clerk@acme.test'],
      ['Goods in', '+205', '', '205', 'clerk@acme.test'],
    ]);
    expect(view.rows()[0]?.[0]).toMatch(/2026/);
    expect(view.range()).toBe('1–3 of 3 entries');
    expect(view.element.querySelector('mat-card')).toBeNull();
  });

  it('pages with Previous and Next instead of Show more', async () => {
    const view = await render();
    entriesRequest().flush({ items: [entry('e-3'), entry('e-2')], nextCursor: 'c2', total: 3 });
    lookups();
    await view.detect();
    const prefetch = entriesRequest();
    expect(paramsOf(prefetch)).toEqual({ size: '25', after: 'c2' });
    prefetch.flush({ items: [entry('e-1')], nextCursor: null });
    await view.detect();

    expect(view.button('Show more')).toBeUndefined();
    view.button('Next')?.click();
    await view.detect();

    expect(view.rows().length).toBe(1);
    expect(view.range()).toBe('26–26 of 3 entries');
    expect(view.button('Next')?.disabled).toBe(true);
  });

  it('searches the email and filters by kind and reason, from the first page with the total', async () => {
    const view = await render();
    entriesRequest().flush({ items: [entry('e-1')], nextCursor: null, total: 1 });
    lookups();
    await view.detect();

    await view.search(' clerk ');
    const searched = entriesRequest();
    expect(paramsOf(searched)).toEqual({ size: '25', q: 'clerk', includeTotal: 'true' });
    searched.flush({ items: [entry('e-1')], nextCursor: null, total: 1 });
    await view.detect();

    await view.pick(0, kindsUrl, 'Correction');
    const byKind = entriesRequest();
    expect(paramsOf(byKind)).toEqual({ size: '25', q: 'clerk', kind: 'adjusted', includeTotal: 'true' });
    byKind.flush({ items: [entry('e-2', { kind: 'adjusted', reason: 'lost' })], nextCursor: null, total: 1 });
    await view.detect();

    await view.pick(1, reasonsUrl, 'Broken');
    const byReason = entriesRequest();
    expect(paramsOf(byReason)).toEqual({ size: '25', q: 'clerk', kind: 'adjusted', reason: 'damaged', includeTotal: 'true' });
    byReason.flush({ items: [], nextCursor: null, total: 0 });
    await view.detect();

    expect(view.element.textContent).toContain('No entries match these filters.');
    view.button('Clear filters')?.click();
    expect(paramsOf(entriesRequest())).toEqual({ size: '25', includeTotal: 'true' });
  });

  it('leaves the names empty when the lookups cannot be loaded', async () => {
    const view = await render();
    entriesRequest().flush({ items: [entry('e-1')], nextCursor: null });
    lookups(true);
    await view.detect();

    expect(view.rows()[0]?.[1]).toBe('');
  });

  it('offers to try again when the history cannot be loaded', async () => {
    const view = await render();
    entriesRequest().flush({}, { status: 500, statusText: 'Error' });
    lookups();
    await view.detect();
    expect(view.element.textContent).toContain('The history could not be loaded.');

    view.button('Try again')?.click();
    entriesRequest().flush({ items: [entry('e-1')], nextCursor: null });
    await view.detect();

    expect(view.rows().length).toBe(1);
  });

  it('says when there is no access', async () => {
    const view = await render();
    entriesRequest().flush({ status: 403, code: 'permission-denied' }, { status: 403, statusText: 'Forbidden' });
    lookups();
    await view.detect();

    expect(view.element.textContent).toContain("You don't have access to stock history.");
    expect(view.button('Try again')).toBeUndefined();
  });

  it('says when there are no entries yet, and has a Close button', async () => {
    const view = await render();
    entriesRequest().flush({ items: [], nextCursor: null, total: 0 });
    lookups();
    await view.detect();

    expect(view.element.textContent).toContain('No entries yet.');
    expect(view.button('Clear filters')).toBeUndefined();
    expect(view.button('Close')).toBeDefined();
  });
});
