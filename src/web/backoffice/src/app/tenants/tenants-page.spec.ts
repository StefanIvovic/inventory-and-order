import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { iconOf, isFilled, layoutOf } from '../testing/layout';
import { paramsOf, renderTable } from '../testing/table-view';
import { textOf } from '../testing/text';
import { TenantItem, TenantList, TenantsApi } from './tenants-api';
import { TenantsPage } from './tenants-page';

const platformAdmin = { ...staffUser, userType: 'platform' as const, tenantId: null };

function tenant(slug: string): TenantItem {
  return { id: slug, slug, name: `${slug} Ltd`, createdAt: '2026-11-20T09:00:00Z' };
}

function list(slugs: string[], change: Partial<TenantList> = {}): TenantList {
  return { items: slugs.map(tenant), nextCursor: null, actions: { canCreate: true }, ...change };
}

describe('TenantsPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => harness.http.verify());

  function listRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === TenantsApi.url);
  }

  async function loaded(first: TenantList = list(['acme', 'globex'], { total: 2 })) {
    await loadAs(harness, platformAdmin);
    const view = await renderTable(TenantsPage);
    listRequest().flush(first);
    await view.detect();
    return view;
  }

  it('is not available to staff and asks for nothing', async () => {
    await loadAs(harness, staffUser);
    const view = await renderTable(TenantsPage);

    expect(view.element.textContent).toContain("This page isn't available to you.");
    harness.http.expectNone(() => true);
  });

  it('shows the identifier, name and creation time with the total', async () => {
    const view = await loaded();

    expect(view.rows().map((row) => row.slice(0, 2))).toEqual([
      ['acme', 'acme Ltd'],
      ['globex', 'globex Ltd'],
    ]);
    expect(view.rows()[0]?.[2]).toMatch(/2026/);
    expect(view.range()).toBe('1–2 of 2 tenants');
  });

  it('searches tenants and says when nothing matches, then clears the search', async () => {
    const view = await loaded();

    await view.search(' zzz ');
    const searched = listRequest();
    expect(paramsOf(searched)).toEqual({ size: '25', q: 'zzz', includeTotal: 'true' });
    searched.flush(list([], { total: 0 }));
    await view.detect();

    expect(view.element.textContent).toContain('No tenants match this search.');
    view.button('Clear filters')?.click();
    await view.detect();
    expect(paramsOf(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
  });

  it('says when there are no tenants, without Clear filters', async () => {
    const view = await loaded(list([], { total: 0 }));

    expect(view.element.textContent).toContain('No tenants yet.');
    expect(view.button('Clear filters')).toBeUndefined();
  });

  it('accepts at most 200 characters in the search', async () => {
    const view = await loaded();

    expect(view.element.querySelector<HTMLInputElement>('input[data-filter="q"]')?.maxLength).toBe(200);
  });

  it.each([
    [true, true],
    [false, false],
  ])('shows Create tenant only when allowed (canCreate %s)', async (canCreate, shown) => {
    const view = await loaded(list(['acme'], { actions: { canCreate } }));

    expect(view.button('Create tenant') !== undefined).toBe(shown);
  });

  it('restarts with the search and size kept, and confirms, after a tenant is created', async () => {
    await loadAs(harness, platformAdmin);
    vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of('acme') } as never);
    const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
    const view = await renderTable(TenantsPage);
    listRequest().flush(list(['acme'], { total: 1 }));
    await view.detect();
    await view.choose('size', '10');
    listRequest().flush(list(['acme'], { total: 1 }));
    await view.search('ac');
    listRequest().flush(list(['acme'], { total: 1 }));
    await view.detect();

    view.button('Create tenant')?.click();
    await view.detect();

    expect(paramsOf(listRequest())).toEqual({ size: '10', q: 'ac', includeTotal: 'true' });
    expect(snack).toHaveBeenCalledWith('Tenant acme created.', undefined, expect.objectContaining({ duration: 5000 }));
  });

  it('does not reload when the dialog is cancelled', async () => {
    vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(undefined) } as never);
    const view = await loaded();

    view.button('Create tenant')?.click();
    await view.detect();

    harness.http.expectNone((request) => request.url === TenantsApi.url);
  });

  describe('layout', () => {
    it('has the title row with Create tenant as the filled main action, the search on one card and the list with paging on another', async () => {
      const view = await loaded(list(['acme'], { actions: { canCreate: true } }));
      const layout = layoutOf(view.element);

      expect(layout.title).toBe('Tenants');
      expect(textOf(layout.mainAction)).toBe('Create tenant');
      expect(iconOf(layout.mainAction)).toBe('add');
      expect(isFilled(layout.mainAction)).toBe(true);
      expect(layout.filters?.querySelector('[data-filter="q"]')).not.toBeNull();
      expect(iconOf(view.element.querySelector('button[aria-label="Search tenants"]'))).toBe('search');
      expect(layout.list?.querySelector('table')).not.toBeNull();
      expect(layout.list?.querySelector('.paging [data-filter="size"]')).not.toBeNull();
    });

    it('keeps the title row while loading or failing, with the message inside a card', async () => {
      await loadAs(harness, platformAdmin);
      const view = await renderTable(TenantsPage);
      expect(layoutOf(view.element).title).toBe('Tenants');
      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();

      listRequest().flush({}, { status: 500, statusText: 'Error' });
      await view.detect();
      expect(layoutOf(view.element).list?.textContent).toContain('Tenants could not be loaded.');
      expect(iconOf(view.button('Try again'))).toBe('refresh');
      view.button('Try again')?.click();
      await view.detect();
      listRequest().flush(list([], { total: 0 }));
      await view.detect();
      expect(layoutOf(view.element).list?.textContent).toContain('No tenants yet.');
    });
  });
});
