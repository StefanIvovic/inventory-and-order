import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SessionHarness, customer, loadAs, setUpSession } from '../session/testing/session-harness';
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

  function render() {
    const fixture = TestBed.createComponent(CatalogPage);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const detect = () => fixture.detectChanges();
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === text);
    const rows = () =>
      Array.from(element.querySelectorAll('tr[mat-row]')).map((row) => Array.from(row.querySelectorAll('td')).map((cell) => cell.textContent?.trim()));
    const links = () => Array.from(element.querySelectorAll<HTMLAnchorElement>('tr[mat-row] a')).map((link) => link.getAttribute('href'));
    const range = () => element.querySelector('.range')?.textContent?.trim();
    const sizes = async () => {
      element.querySelector<HTMLElement>('mat-select[data-filter="size"] .mat-mdc-select-trigger')?.click();
      detect();
      await fixture.whenStable();
      const texts = Array.from(document.querySelectorAll<HTMLElement>('mat-option')).map((option) => option.textContent?.trim());
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      detect();
      await fixture.whenStable();
      return texts;
    };
    const resize = async (size: string) => {
      element.querySelector<HTMLElement>('mat-select[data-filter="size"] .mat-mdc-select-trigger')?.click();
      detect();
      await fixture.whenStable();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((option) => option.textContent?.trim() === size)?.click();
      detect();
    };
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
      element.querySelector<HTMLButtonElement>('button[aria-label="Search products"]')?.click();
      detect();
    };
    return { element, detect, button, rows, links, range, sizes, resize, search, type, enter, press };
  }

  function listRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === CatalogApi.url);
  }

  function params(request: TestRequest): Record<string, string | null> {
    return Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]));
  }

  async function loaded(first: CatalogList = list([item('MUG')], { total: 1 })) {
    await loadAs(harness, customer);
    const view = render();
    listRequest().flush(first);
    view.detect();
    return view;
  }

  describe('states', () => {
    it('asks a visitor to sign in and loads nothing', async () => {
      await loadAs(harness, null);
      const view = render();

      expect(view.element.textContent).toContain('Sign in to see the products.');
      expect(view.button('Sign in')).toBeDefined();
      harness.http.expectNone(() => true);
    });

    it('shows a progress bar while the first page loads, then the products with the total', async () => {
      await loadAs(harness, customer);
      const view = render();
      expect(view.element.querySelector('mat-progress-bar')).not.toBeNull();

      const first = listRequest();
      expect(params(first)).toEqual({ size: '25', includeTotal: 'true' });
      first.flush(list([item('TSHIRT-RED', { name: 'Red T-shirt' }), item('MUG', { price: 7, currency: 'USD' })], { total: 2 }));
      view.detect();

      expect(view.rows()).toEqual([
        ['TSHIRT-RED', 'Red T-shirt', '19.9 EUR'],
        ['MUG', 'MUG name', '7 USD'],
      ]);
      expect(view.links()).toEqual(['/demo/products/id-TSHIRT-RED', '/demo/products/id-MUG']);
      expect(view.range()).toBe('1–2 of 2 products');
      expect(view.element.querySelector('mat-progress-bar')).toBeNull();
    });

    it('says when the shop has no products yet', async () => {
      const view = await loaded(list([], { total: 0 }));

      expect(view.element.textContent).toContain('No products yet.');
    });

    it('offers to try again when loading fails', async () => {
      await loadAs(harness, customer);
      const view = render();
      listRequest().flush({}, { status: 500, statusText: 'Error' });
      view.detect();
      expect(view.element.textContent).toContain('Products could not be loaded.');

      view.button('Try again')?.click();
      listRequest().flush(list([item('MUG')]));
      view.detect();
      expect(view.rows().length).toBe(1);
    });

    it('shows the sign-in prompt when the session has ended', async () => {
      await loadAs(harness, customer);
      const view = render();
      listRequest().flush({}, { status: 401, statusText: 'Unauthorized' });
      view.detect();

      expect(view.element.textContent).toContain('Sign in to see the products.');
    });
  });

  describe('paging', () => {
    it('offers 10, 25 and 50 rows per page and restarts with the total when the size changes', async () => {
      const view = await loaded();

      expect(await view.sizes()).toEqual(['10', '25', '50']);
      await view.resize('10');

      expect(params(listRequest())).toEqual({ size: '10', includeTotal: 'true' });
    });

    it('pages with Next from the prefetched page and Previous from the seen page', async () => {
      const view = await loaded(list([item('A-1'), item('A-2')], { total: 5, nextCursor: 'c2' }));
      const prefetch = listRequest();
      expect(params(prefetch)).toEqual({ size: '25', after: 'c2' });
      prefetch.flush(list([item('A-3'), item('A-4')], { nextCursor: 'c3' }));
      view.detect();
      expect(view.button('Previous')?.disabled).toBe(true);

      view.button('Next')?.click();
      view.detect();
      expect(view.rows().map((row) => row[0])).toEqual(['A-3', 'A-4']);
      expect(view.range()).toBe('26–27 of 5 products');
      listRequest().flush(list([item('A-5')]));
      view.detect();

      view.button('Previous')?.click();
      view.detect();
      expect(view.rows().map((row) => row[0])).toEqual(['A-1', 'A-2']);
      harness.http.expectNone((request) => request.url === CatalogApi.url);
    });

    it('asks for a page that is not cached yet and disables Next on the last page', async () => {
      const view = await loaded(list([item('A-1')], { total: 2, nextCursor: 'c2' }));
      listRequest().flush({}, { status: 500, statusText: 'Error' });
      view.detect();

      view.button('Next')?.click();
      const page = listRequest();
      expect(params(page)).toEqual({ size: '25', after: 'c2' });
      page.flush(list([item('A-2')]));
      view.detect();

      expect(view.rows().map((row) => row[0])).toEqual(['A-2']);
      expect(view.button('Next')?.disabled).toBe(true);
    });

    it('restarts at the first page with the total when the page token is refused', async () => {
      const view = await loaded(list([item('A-1')], { total: 2, nextCursor: 'c2' }));
      listRequest().flush({}, { status: 500, statusText: 'Error' });
      view.detect();

      view.button('Next')?.click();
      listRequest().flush({ status: 422, code: 'invalid-cursor' }, { status: 422, statusText: 'Unprocessable' });

      expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
    });
  });

  describe('search', () => {
    it('sends nothing while typing', async () => {
      const view = await loaded();

      view.type('mu');

      harness.http.expectNone((request) => request.url === CatalogApi.url);
    });

    it('searches the trimmed text with the total on Enter and on the search button', async () => {
      const view = await loaded();

      view.type('  Mug ');
      view.enter();
      expect(params(listRequest())).toEqual({ size: '25', q: 'Mug', includeTotal: 'true' });

      view.type('red');
      view.press();
      expect(params(listRequest())).toEqual({ size: '25', q: 'red', includeTotal: 'true' });
    });

    it('says when nothing matches and clears the search', async () => {
      const view = await loaded();
      view.type('zzz');
      view.enter();
      listRequest().flush(list([], { total: 0 }));
      view.detect();

      expect(view.element.textContent).toContain('No products match this search.');
      expect(view.element.textContent).not.toContain('No products yet.');
      view.button('Clear search')?.click();
      view.detect();

      expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
      expect(view.search().value).toBe('');
    });

    it('shows the search icon on the search button', async () => {
      const view = await loaded();

      expect(view.element.querySelector('button[aria-label="Search products"] mat-icon')?.textContent?.trim()).toBe('search');
    });

    it('accepts at most 200 characters', async () => {
      const view = await loaded();

      expect(view.search().maxLength).toBe(200);
    });
  });
});
