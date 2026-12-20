import { TestRequest } from '@angular/common/http/testing';
import { SessionHarness, customer, loadAs, setUpSession } from '../session/testing/session-harness';
import { TableView, paramsOf, renderTable } from '../testing/table-view';
import { CatalogApi, CatalogItem, CatalogList } from './catalog-api';
import { CatalogPage } from './catalog-page';

function item(sku: string, change: Partial<CatalogItem> = {}): CatalogItem {
  return { id: `id-${sku}`, sku, name: `${sku} name`, price: 19.9, currency: 'EUR', ...change };
}

function list(items: CatalogItem[], change: Partial<CatalogList> = {}): CatalogList {
  return { items, nextCursor: null, ...change };
}

describe('CatalogPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => harness.http.verify());

  function listRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === CatalogApi.url);
  }

  async function loaded(first: CatalogList = list([item('MUG')], { total: 1 })): Promise<TableView<CatalogPage>> {
    await loadAs(harness, customer);
    const view = await renderTable(CatalogPage);
    listRequest().flush(first);
    await view.detect();
    return view;
  }

  it('has the page header Products', async () => {
    const view = await loaded();

    expect(view.element.querySelector('app-page-header h1')?.textContent?.trim()).toBe('Products');
  });

  it('asks a visitor to sign in on a card and loads nothing', async () => {
    await loadAs(harness, null);
    const view = await renderTable(CatalogPage);

    const card = view.element.querySelector('app-sign-in-prompt mat-card');
    expect(card?.textContent).toContain('Sign in to see the products.');
    expect(view.button('Sign in')).toBeDefined();
    expect(view.element.querySelector('app-data-table')).toBeNull();
    harness.http.expectNone(() => true);
  });

  it('shows the products on the shared table with links and the total', async () => {
    await loadAs(harness, customer);
    const view = await renderTable(CatalogPage);
    expect(view.element.querySelector('app-data-table mat-progress-bar')?.getAttribute('aria-label')).toBe('Loading products');

    const first = listRequest();
    expect(paramsOf(first)).toEqual({ size: '25', includeTotal: 'true' });
    first.flush(list([item('TSHIRT-RED', { name: 'Red T-shirt' }), item('MUG', { price: 7, currency: 'USD' })], { total: 2 }));
    await view.detect();

    expect(Array.from(view.element.querySelectorAll('th')).map((cell) => cell.textContent?.trim())).toEqual(['SKU', 'Name', 'Price']);
    expect(view.rows()).toEqual([
      ['TSHIRT-RED', 'Red T-shirt', '19.9 EUR'],
      ['MUG', 'MUG name', '7 USD'],
    ]);
    const links = Array.from(view.element.querySelectorAll<HTMLAnchorElement>('tr[mat-row] a'));
    expect(links.map((link) => link.getAttribute('href'))).toEqual(['/demo/products/id-TSHIRT-RED', '/demo/products/id-MUG']);
    expect(links[0]?.getAttribute('title')).toBe('Red T-shirt');
    expect(view.range()).toBe('1–2 of 2 products');
  });

  it('puts the search and the table on their own cards', async () => {
    const view = await loaded();

    expect(view.element.querySelector('mat-card.filters-card input[data-filter="q"]')).not.toBeNull();
    expect(view.element.querySelector('mat-card.list-card table')).not.toBeNull();
  });

  it('says when the shop has no products yet', async () => {
    const view = await loaded(list([], { total: 0 }));

    expect(view.element.textContent).toContain('No products yet.');
    expect(view.button('Clear filters')).toBeUndefined();
  });

  it('offers to try again when loading fails', async () => {
    await loadAs(harness, customer);
    const view = await renderTable(CatalogPage);
    listRequest().flush({}, { status: 500, statusText: 'Error' });
    await view.detect();
    expect(view.element.textContent).toContain('Products could not be loaded.');

    view.button('Try again')?.click();
    await view.detect();
    listRequest().flush(list([item('MUG')]));
    await view.detect();
    expect(view.rows().length).toBe(1);
  });

  it('shows the sign-in prompt when the session has ended', async () => {
    await loadAs(harness, customer);
    const view = await renderTable(CatalogPage);
    listRequest().flush({}, { status: 401, statusText: 'Unauthorized' });
    await view.detect();

    expect(view.element.textContent).toContain('Sign in to see the products.');
  });

  it('sends nothing while typing and searches the trimmed text on Enter', async () => {
    const view = await loaded();
    const input = view.element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;
    input.value = 'mu';
    input.dispatchEvent(new Event('input'));
    await view.detect();
    harness.http.expectNone((request) => request.url === CatalogApi.url);

    await view.search('  Mug ');
    const search = listRequest();
    expect(paramsOf(search)).toEqual({ size: '25', q: 'Mug', includeTotal: 'true' });
    search.flush(list([item('MUG')], { total: 1 }));
  });

  it('says when nothing matches and clears the search with Clear filters', async () => {
    const view = await loaded();
    await view.search('zzz');
    listRequest().flush(list([], { total: 0 }));
    await view.detect();

    expect(view.element.textContent).toContain('No products match this search.');
    expect(view.element.textContent).not.toContain('No products yet.');
    view.button('Clear filters')?.click();
    await view.detect();

    expect(paramsOf(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
    expect(view.element.querySelector<HTMLInputElement>('input[data-filter="q"]')?.value).toBe('');
  });

  it('labels the search button and accepts at most 200 characters', async () => {
    const view = await loaded();

    expect(view.element.querySelector('button[aria-label="Search products"] mat-icon')?.textContent?.trim()).toBe('search');
    expect(view.element.querySelector<HTMLInputElement>('input[data-filter="q"]')?.maxLength).toBe(200);
  });

  it('offers 10, 25 and 50 rows per page', async () => {
    const view = await loaded();

    expect(await view.options('size')).toEqual(['10', '25', '50']);
  });
});
