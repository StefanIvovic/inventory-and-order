import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { SessionHarness, setUpSession } from '../session/testing/session-harness';
import { iconOf, layoutOf } from '../testing/layout';
import { paramsOf, renderTable } from '../testing/table-view';
import { textOf } from '../testing/text';
import { StaffRoleList } from './access-api';
import { PersonRolesDialog } from './person-roles-dialog';
import { StaffRolesList } from './staff-roles-list';
import { inventory, inventoryRoles, member, product, productRoles } from './testing/access-fixtures';

const sections = [
  { service: product, roles: productRoles.roles },
  { service: inventory, roles: inventoryRoles.roles },
];

describe('StaffRolesList', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => harness.http.verify());

  function render(q = '') {
    return renderTable(StaffRolesList, (fixture) => {
      fixture.componentRef.setInput('service', inventory);
      fixture.componentRef.setInput('roles', inventoryRoles.roles);
      fixture.componentRef.setInput('q', q);
      fixture.componentRef.setInput('sections', sections);
    });
  }

  function staffRequest(): TestRequest {
    TestBed.tick();
    return harness.http.expectOne((request) => request.url === '/api/inventory/staff');
  }

  function page(items: StaffRoleList['items'], nextCursor: string | null = null, total?: number): StaffRoleList {
    return { items, nextCursor, total };
  }

  it("lists the service's staff with role names and the total, and says when there are no roles or no email yet", async () => {
    const view = await render();

    const request = staffRequest();
    expect(paramsOf(request)).toEqual({ size: '25', includeTotal: 'true' });
    request.flush(page([member('ann@demo.test', ['inventory.operator', 'inventory.viewer']), member('bob@demo.test'), member(null, ['inventory.manager'])], null, 3));
    await view.detect();

    expect(view.rows().map((row) => row.slice(0, 2))).toEqual([
      ['ann@demo.test', 'Operator, Viewer'],
      ['bob@demo.test', 'No roles'],
      ['No email yet', 'Manager'],
    ]);
    expect(view.range()).toBe('1–3 of 3 staff');
  });

  it('starts with the search text it is given and shares the text it searches', async () => {
    const view = await render('ann');

    staffRequest().flush(page([]));
    await view.detect();
    expect(view.element.querySelector<HTMLInputElement>('input[data-filter="q"]')?.value).toBe('ann');

    await view.search(' bo ');
    expect(paramsOf(staffRequest())).toEqual({ size: '25', q: 'bo', includeTotal: 'true' });
    expect(view.fixture.componentInstance.q()).toBe('bo');
  });

  it("offers the service's roles, starting at Any, and filters by the one picked", async () => {
    const view = await render();
    staffRequest().flush(page([]));
    await view.detect();

    expect(await view.options('role')).toEqual(['Any', 'Manager', 'Operator', 'Viewer']);

    await view.choose('role', 'Operator');
    expect(paramsOf(staffRequest())).toEqual({ size: '25', role: 'inventory.operator', includeTotal: 'true' });
  });

  it('offers rows per page and pages back from what it has seen', async () => {
    const view = await render();
    staffRequest().flush(page([member('ann@demo.test')], 'c1', 2));
    await view.detect();
    const prefetch = staffRequest();
    expect(paramsOf(prefetch)).toEqual({ size: '25', after: 'c1' });
    prefetch.flush(page([member('bob@demo.test')]));
    await view.detect();

    view.button('Next')!.click();
    await view.detect();
    expect(view.rows()[0]?.[0]).toBe('bob@demo.test');
    expect(view.range()).toBe('26–26 of 2 staff');

    view.button('Previous')!.click();
    await view.detect();
    harness.http.expectNone((request) => request.url === '/api/inventory/staff');
    expect(view.rows()[0]?.[0]).toBe('ann@demo.test');

    await view.choose('size', '10');
    expect(paramsOf(staffRequest())).toEqual({ size: '10', includeTotal: 'true' });
  });

  it('says nobody matches, that someone added moments ago can take a few seconds to appear, and clears the filters', async () => {
    const view = await render('zz');
    staffRequest().flush(page([], null, 0));
    await view.detect();

    expect(view.element.textContent).toContain('Nobody matches. Someone added moments ago can take a few seconds to appear.');
    view.button('Clear filters')!.click();
    expect(paramsOf(staffRequest())).toEqual({ size: '25', includeTotal: 'true' });
    expect(view.fixture.componentInstance.q()).toBe('');
  });

  it('says the list could not be loaded and offers to try again', async () => {
    const view = await render();
    staffRequest().flush({}, { status: 500, statusText: 'Error' });
    await view.detect();

    expect(view.element.textContent).toContain('Staff could not be loaded.');
    view.button('Try again')!.click();
    staffRequest().flush(page([member('ann@demo.test')]));
    await view.detect();
    expect(view.rows().map((row) => row[0])).toEqual(['ann@demo.test']);
  });

  it('offers Roles only where roles can be assigned, opens every section, and reloads the page it is on after a change', async () => {
    const results = [false, true];
    const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockImplementation(() => ({ afterClosed: () => of(results.shift()) }) as never);
    const view = await render();
    staffRequest().flush(page([member('ann@demo.test')], 'c1'));
    await view.detect();
    staffRequest().flush(page([member('cid@demo.test'), { ...member('bob@demo.test'), actions: { canAssignRoles: false } }]));
    await view.detect();
    view.button('Next')!.click();
    await view.detect();

    const rolesButtons = Array.from(view.element.querySelectorAll('tr[mat-row]')).map((row) => (row.querySelector('button') ? textOf(row.querySelector('button')) : undefined));
    expect(rolesButtons).toEqual(['Roles', undefined]);

    view.button('Roles')!.click();
    expect(open).toHaveBeenCalledWith(PersonRolesDialog, { data: { person: { id: 'cid@demo.test', email: 'cid@demo.test' }, sections } });
    TestBed.tick();
    harness.http.expectNone((request) => request.url === '/api/inventory/staff');

    view.button('Roles')!.click();
    expect(paramsOf(staffRequest())).toEqual({ size: '25', after: 'c1' });
  });

  describe('layout', () => {
    it('puts the filters on one card and the list with paging on another, with icons on the actions', async () => {
      const view = await render();
      staffRequest().flush(page([member('ann@demo.test')]));
      await view.detect();
      const layout = layoutOf(view.element);

      expect(layout.filters?.querySelector('[data-filter="q"]')).not.toBeNull();
      expect(layout.filters?.querySelector('mat-select[data-filter="role"]')).not.toBeNull();
      expect(layout.list?.querySelector('table')).not.toBeNull();
      expect(layout.list?.querySelector('.paging [data-filter="size"]')).not.toBeNull();
      expect(iconOf(view.element.querySelector('button[aria-label="Search email"]'))).toBe('search');
      expect(iconOf(view.button('Roles'))).toBe('manage_accounts');
    });

    it('shows loading inside the list card', async () => {
      const view = await render();

      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();
      staffRequest().flush(page([]));
    });
  });
});
