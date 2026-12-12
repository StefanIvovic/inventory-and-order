import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { SessionHarness, setUpSession } from '../session/testing/session-harness';
import { StaffRoleList } from './access-api';
import { PersonRolesDialog } from './person-roles-dialog';
import { StaffRolesList } from './staff-roles-list';
import { iconOf, layoutOf } from '../testing/layout';
import { textOf } from '../testing/text';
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
    const fixture = TestBed.createComponent(StaffRolesList);
    fixture.componentRef.setInput('service', inventory);
    fixture.componentRef.setInput('roles', inventoryRoles.roles);
    fixture.componentRef.setInput('q', q);
    fixture.componentRef.setInput('sections', sections);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const detect = () => fixture.detectChanges();
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text || candidate.getAttribute('aria-label') === text);
    const rows = () => Array.from(element.querySelectorAll('tr[mat-row]')).map((row) => Array.from(row.querySelectorAll('td')).slice(0, 2).map((cell) => textOf(cell)));
    const search = element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;
    const type = (text: string) => {
      search.value = text;
      search.dispatchEvent(new Event('input'));
      detect();
    };
    const enter = () => {
      search.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      detect();
    };
    const options = async () => {
      const select = element.querySelector<HTMLElement>('mat-select[data-filter="role"]')!;
      select.querySelector<HTMLElement>('.mat-mdc-select-trigger')?.click();
      detect();
      await fixture.whenStable();
      const panel = document.getElementById(select.getAttribute('aria-controls') ?? '');
      return Array.from(panel?.querySelectorAll<HTMLElement>('mat-option') ?? []);
    };
    return { fixture, element, detect, button, rows, search, type, enter, options };
  }

  function staffRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === '/api/inventory/staff');
  }

  function params(request: TestRequest): Record<string, string | null> {
    return Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]));
  }

  function page(items: StaffRoleList['items'], nextCursor: string | null = null): StaffRoleList {
    return { items, nextCursor };
  }

  it("lists the service's staff with role names, and says when there are no roles or no email yet", () => {
    const view = render();

    const request = staffRequest();
    expect(params(request)).toEqual({ size: '25' });
    request.flush(page([member('ann@demo.test', ['inventory.operator', 'inventory.viewer']), member('bob@demo.test'), member(null, ['inventory.manager'])]));
    view.detect();

    expect(view.rows()).toEqual([
      ['ann@demo.test', 'Operator, Viewer'],
      ['bob@demo.test', 'No roles'],
      ['No email yet', 'Manager'],
    ]);
  });

  it('starts with the search text it is given', () => {
    const view = render('ann');

    expect(params(staffRequest())).toEqual({ size: '25', q: 'ann' });
    expect(view.search.value).toBe('ann');
  });

  it('searches on Enter or the button, not while typing, and shares the text', () => {
    const view = render();
    staffRequest().flush(page([]));

    view.type('an');
    harness.http.expectNone((request) => request.url === '/api/inventory/staff');

    view.enter();
    expect(params(staffRequest())).toEqual({ size: '25', q: 'an' });
    expect(view.fixture.componentInstance.q()).toBe('an');

    view.type(' bo ');
    view.button('Search email')!.click();
    view.detect();
    expect(params(staffRequest())).toEqual({ size: '25', q: 'bo' });
    expect(view.fixture.componentInstance.q()).toBe('bo');
  });

  it("offers the service's roles, starting at Any, and filters by the one picked", async () => {
    const view = render();
    staffRequest().flush(page([]));

    await view.fixture.whenStable();
    view.detect();
    expect(view.element.querySelector('mat-select[data-filter="role"]')?.textContent).toContain('Any');

    const options = await view.options();
    expect(options.map((option) => option.textContent?.trim())).toEqual(['Any', 'Manager', 'Operator', 'Viewer']);

    options.find((option) => option.textContent?.trim() === 'Operator')!.click();
    view.detect();
    expect(params(staffRequest())).toEqual({ size: '25', role: 'inventory.operator' });
  });

  it('pages with Next and Previous', () => {
    const view = render();
    staffRequest().flush(page([member('ann@demo.test')], 'c1'));
    view.detect();
    expect(view.button('Previous')!.disabled).toBe(true);

    view.button('Next')!.click();
    view.detect();
    const second = staffRequest();
    expect(params(second)).toEqual({ size: '25', after: 'c1' });
    second.flush(page([member('bob@demo.test')]));
    view.detect();
    expect(view.rows()).toEqual([['bob@demo.test', 'No roles']]);
    expect(view.button('Next')!.disabled).toBe(true);

    view.button('Previous')!.click();
    view.detect();
    const first = staffRequest();
    expect(params(first)).toEqual({ size: '25' });
    first.flush(page([member('ann@demo.test')], 'c1'));
    view.detect();
    expect(view.rows()).toEqual([['ann@demo.test', 'No roles']]);
  });

  it('says nobody matches, and that someone added moments ago can take a few seconds to appear', () => {
    const view = render('zz');
    staffRequest().flush(page([]));
    view.detect();

    expect(view.element.textContent).toContain('Nobody matches.');
    expect(view.element.textContent).toContain('Someone added moments ago can take a few seconds to appear.');
  });

  it('ignores an answer that came too late', () => {
    const view = render();
    staffRequest().flush(page([]));

    view.type('a');
    view.enter();
    const stale = staffRequest();
    view.type('b');
    view.enter();
    const fresh = staffRequest();
    fresh.flush(page([member('bob@demo.test')]));
    stale.flush(page([member('ann@demo.test')]));
    view.detect();

    expect(view.rows()).toEqual([['bob@demo.test', 'No roles']]);
  });

  it('starts again from the first page when the page token is refused', () => {
    const view = render();
    staffRequest().flush(page([member('ann@demo.test')], 'c1'));
    view.detect();

    view.button('Next')!.click();
    staffRequest().flush({ status: 422, code: 'invalid-cursor' }, { status: 422, statusText: 'Unprocessable' });
    view.detect();

    expect(params(staffRequest())).toEqual({ size: '25' });
  });

  it('says the list could not be loaded and offers to try again', () => {
    const view = render();
    staffRequest().flush({}, { status: 500, statusText: 'Error' });
    view.detect();

    expect(view.element.textContent).toContain('Staff could not be loaded.');
    view.button('Try again')!.click();
    view.detect();
    staffRequest().flush(page([member('ann@demo.test')]));
    view.detect();
    expect(view.rows()).toEqual([['ann@demo.test', 'No roles']]);
  });

  it('offers Roles only where roles can be assigned, opens every section, and reloads after a change', () => {
    const results = [false, true];
    const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockImplementation(() => ({ afterClosed: () => of(results.shift()) }) as never);
    const view = render();
    staffRequest().flush(page([member('ann@demo.test'), { ...member('bob@demo.test'), actions: { canAssignRoles: false } }], 'c1'));
    view.detect();

    const rolesButtons = Array.from(view.element.querySelectorAll('tr[mat-row]')).map((row) => row.querySelector('button') ? textOf(row.querySelector('button')) : undefined);
    expect(rolesButtons).toEqual(['Roles', undefined]);

    view.button('Roles')!.click();
    expect(open).toHaveBeenCalledWith(PersonRolesDialog, { data: { person: { id: 'ann@demo.test', email: 'ann@demo.test' }, sections } });
    harness.http.expectNone((request) => request.url === '/api/inventory/staff');

    view.button('Roles')!.click();
    expect(params(staffRequest())).toEqual({ size: '25' });
  });

  describe('layout', () => {
    it('puts the filters on one card and the list with paging on another, with icons on the actions', () => {
      const view = render();
      staffRequest().flush(page([member('ann@demo.test')]));
      view.detect();
      const layout = layoutOf(view.element);

      expect(layout.filters?.querySelector('[data-filter="q"]')).not.toBeNull();
      expect(layout.filters?.querySelector('mat-select[data-filter="role"]')).not.toBeNull();
      expect(layout.list?.querySelector('table')).not.toBeNull();
      expect(layout.list?.querySelector('.paging')).not.toBeNull();
      expect(iconOf(view.element.querySelector('button[aria-label="Search email"]'))).toBe('search');
      expect(iconOf(view.button('Roles'))).toBe('manage_accounts');
      expect(iconOf(view.button('Previous'))).toBe('chevron_left');
      expect(iconOf(view.button('Next'))).toBe('chevron_right');
    });

    it('shows loading, empty and failed states inside the list card', () => {
      const view = render();
      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();

      staffRequest().flush(page([]));
      view.detect();
      expect(layoutOf(view.element).list?.textContent).toContain('Nobody matches.');

      view.enter();
      staffRequest().flush({}, { status: 500, statusText: 'Error' });
      view.detect();
      expect(layoutOf(view.element).list?.textContent).toContain('Staff could not be loaded.');
      expect(iconOf(view.button('Try again'))).toBe('refresh');
    });
  });
});
