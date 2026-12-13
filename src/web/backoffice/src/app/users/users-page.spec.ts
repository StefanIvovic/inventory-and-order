import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { of } from 'rxjs';
import { LookupsApi } from '../lookups/lookups-api';
import { RolesApi } from '../roles/roles-api';
import { tenantRoles } from '../roles/testing/tenant-roles';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { StaffItem, StaffList, UsersApi } from './users-api';
import { By } from '@angular/platform-browser';
import { MatAutocompleteTrigger } from '@angular/material/autocomplete';
import { UsersPage } from './users-page';
import { iconOf, isFilled, layoutOf } from '../testing/layout';
import { textOf } from '../testing/text';

const platformAdmin = { ...staffUser, userType: 'platform' as const, tenantId: null };
const statuses = [
  { id: 's1', code: 'active', name: 'Working' },
  { id: 's2', code: 'disabled', name: 'Switched off' },
];

function user(email: string, change: Partial<StaffItem> = {}): StaffItem {
  return {
    id: email,
    email,
    userType: 'staff',
    disabled: false,
    roles: [],
    createdAt: '2026-11-20T09:00:00Z',
    actions: { canDisable: true, canAssignRoles: true },
    ...change,
  };
}

function list(items: StaffItem[], change: Partial<StaffList> = {}): StaffList {
  return { items, nextCursor: null, actions: { canCreate: true }, ...change };
}

const forbidden = { type: 'https://tools.ietf.org/html/rfc9110#section-15.5.4', title: 'Forbidden', status: 403, code: 'permission-denied' };

describe('UsersPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    harness = setUpSession();
  });

  afterEach(() => {
    vi.useRealTimers();
    harness.http.verify();
  });

  async function render() {
    const fixture = TestBed.createComponent(UsersPage);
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
    const range = () => element.querySelector('.range')?.textContent?.trim();
    const choose = async (filter: string, option: string) => {
      element.querySelector<HTMLElement>(`mat-select[data-filter="${filter}"] .mat-mdc-select-trigger`)?.click();
      await detect();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((candidate) => candidate.textContent?.trim() === option)?.click();
      await detect();
    };
    const options = async (filter: string) => {
      const select = element.querySelector<HTMLElement>(`mat-select[data-filter="${filter}"]`)!;
      select.querySelector<HTMLElement>('.mat-mdc-select-trigger')?.click();
      await detect();
      const panel = document.getElementById(select.getAttribute('aria-controls') ?? '');
      const texts = Array.from(panel?.querySelectorAll('mat-option') ?? []).map((option) => option.textContent?.trim());
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      await detect();
      return texts;
    };
    const status = async (items: unknown[], pick?: string) => {
      fixture.debugElement.query(By.directive(MatAutocompleteTrigger)).injector.get(MatAutocompleteTrigger).openPanel();
      await detect();
      harness.http
        .expectOne((request) => request.url === LookupsApi.valuesUrl('staff-status') && request.params.get('size') === '50')
        .flush({ items, nextCursor: null });
      await detect();
      const input = element.querySelector<HTMLInputElement>('app-lookup-select input')!;
      const panel = document.getElementById(input.getAttribute('aria-controls') ?? '');
      const found = Array.from(panel?.querySelectorAll<HTMLElement>('mat-option') ?? []);
      if (pick) {
        found.find((option) => option.textContent?.trim() === pick)?.click();
        await detect();
      }

      return found.map((option) => option.textContent?.trim());
    };
    return { element, detect, button, rows, range, choose, options, status };
  }

  function listRequest(): TestRequest {
    return harness.http.expectOne((request) => request.url === UsersApi.url);
  }

  function params(request: TestRequest): Record<string, string | null> {
    return Object.fromEntries(request.request.params.keys().map((key) => [key, request.request.params.get(key)]));
  }

  function flushStart(first: StaffList, extras?: { roles?: unknown; statuses?: unknown; failRoles?: number; failStatuses?: number }) {
    const page = listRequest();
    const roles = harness.http.expectOne(RolesApi.url);
    const lookup = harness.http.expectOne((request) => request.url === LookupsApi.valuesUrl('staff-status'));
    page.flush(first);
    if (extras?.failRoles) {
      roles.flush(extras.failRoles === 403 ? forbidden : {}, { status: extras.failRoles, statusText: 'Error' });
    } else {
      roles.flush(extras?.roles ?? tenantRoles);
    }

    if (extras?.failRoles) {
      return page;
    }

    if (extras?.failStatuses) {
      lookup.flush({}, { status: extras.failStatuses, statusText: 'Error' });
    } else {
      lookup.flush({ items: extras?.statuses ?? statuses, nextCursor: null });
    }

    return page;
  }

  it('is not available to the platform admin and asks for nothing', async () => {
    await loadAs(harness, platformAdmin);
    const { element } = await render();

    expect(element.textContent).toContain("This page isn't available to you.");
    harness.http.expectNone(() => true);
  });

  it('loads the first page with the total, the roles and the status list together, then shows names from them', async () => {
    await loadAs(harness, staffUser);
    const view = await render();
    expect(view.element.querySelector('mat-progress-bar')).not.toBeNull();

    const page = flushStart(
      list(
        [
          user('ann@demo.test', { roles: ['identity.administrator', 'identity.viewer'] }),
          user('bob@demo.test', { disabled: true, actions: { canDisable: false, canAssignRoles: false } }),
        ],
        { total: 2 },
      ),
    );
    await view.detect();

    expect(params(page)).toEqual({ size: '25', includeTotal: 'true' });
    expect(view.rows().map((row) => row.slice(0, 3))).toEqual([
      ['ann@demo.test', 'Administrator, Viewer', 'Working'],
      ['bob@demo.test', 'No roles', 'Switched off'],
    ]);
    expect(view.rows()[0]?.[3]).toMatch(/2026/);
    expect(view.range()).toBe('1–2 of 2 users');
  });

  it.each([
    ['the roles', { failRoles: 500 }, 'Users could not be loaded.'],
    ['the status list', { failStatuses: 500 }, 'Users could not be loaded.'],
    ['the roles with 403', { failRoles: 403 }, "You don't have access to users."],
  ])('shows the page error when %s cannot be loaded', async (_, extras, text) => {
    await loadAs(harness, staffUser);
    const view = await render();

    flushStart(list([user('ann@demo.test')]), extras);
    await view.detect();

    expect(view.element.textContent).toContain(text);
    expect(view.rows()).toEqual([]);
  });

  it('shows no-access on 403 and try again on other failures', async () => {
    await loadAs(harness, staffUser);
    const view = await render();
    listRequest().flush(forbidden, { status: 403, statusText: 'Forbidden' });
    harness.http.expectOne(RolesApi.url);
    harness.http.expectOne((request) => request.url === LookupsApi.valuesUrl('staff-status'));
    await view.detect();
    expect(view.element.textContent).toContain("You don't have access to users.");

    const second = await render();
    listRequest().flush({}, { status: 500, statusText: 'Error' });
    harness.http.expectOne(RolesApi.url).flush(tenantRoles);
    harness.http.expectOne((request) => request.url === LookupsApi.valuesUrl('staff-status')).flush({ items: statuses, nextCursor: null });
    await second.detect();
    expect(second.element.textContent).toContain('Users could not be loaded.');

    second.button('Try again')?.click();
    await second.detect();
    listRequest().flush(list([user('ann@demo.test')]));
    await second.detect();
    expect(second.rows().length).toBe(1);
  });

  it.each([
    [true, true],
    [false, false],
  ])('shows Add staff user only when allowed (canCreate %s), and row actions only from their flags', async (canCreate, shown) => {
    await loadAs(harness, staffUser);
    const view = await render();
    flushStart(
      list([user('ann@demo.test', { actions: { canDisable: false, canAssignRoles: true } }), user('bob@demo.test', { actions: { canDisable: true, canAssignRoles: false } })], {
        actions: { canCreate },
      }),
    );
    await view.detect();

    expect(view.button('Add staff user') !== undefined).toBe(shown);
    expect(view.rows().map((row) => row[4])).toEqual(['', 'Disable']);
  });

  it('takes the filter options from the status list and the roles, writing none itself', async () => {
    await loadAs(harness, staffUser);
    const view = await render();
    flushStart(list([user('ann@demo.test')]), {
      roles: { roles: [{ name: 'identity.auditor', displayName: 'Auditor', permissions: [] }], canAssign: false },
      statuses: [{ id: 'x', code: 'paused', name: 'Paused' }],
    });
    await view.detect();

    expect(await view.status([{ id: 'x', code: 'paused', name: 'Paused' }])).toEqual(['All', 'Paused']);
    expect(await view.options('role')).toEqual(['Any', 'Auditor']);
  });

  it('filters by status and role from the first page, and Clear filters takes both off', async () => {
    await loadAs(harness, staffUser);
    const view = await render();
    flushStart(list([user('a@demo.test')], { total: 1 }));
    await view.detect();

    await view.status(statuses, 'Switched off');
    const byStatus = listRequest();
    expect(params(byStatus)).toEqual({ size: '25', status: 'disabled', includeTotal: 'true' });
    byStatus.flush(list([user('a@demo.test', { disabled: true })], { total: 1 }));
    await view.detect();

    await view.choose('role', 'Viewer');
    const filtered = listRequest();
    expect(params(filtered)).toEqual({ size: '25', status: 'disabled', role: 'identity.viewer', includeTotal: 'true' });
    filtered.flush(list([], { total: 0 }));
    await view.detect();

    expect(view.element.textContent).toContain('No users match these filters.');
    view.button('Clear filters')?.click();
    await view.detect();
    expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
  });

  it('reloads and confirms after a staff user is added', async () => {
    await loadAs(harness, staffUser);
    const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of('clerk@demo.test') } as never);
    const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
    const view = await render();
    flushStart(list([user('a@demo.test')]));
    await view.detect();

    view.button('Add staff user')?.click();
    await view.detect();

    expect(open).toHaveBeenCalled();
    expect(snack).toHaveBeenCalledWith('Staff user clerk@demo.test added.', undefined, expect.objectContaining({ duration: 5000 }));
    expect(params(listRequest())).toEqual({ size: '25', includeTotal: 'true' });
  });

  it('offers no Roles button, because roles are given on Access', async () => {
    await loadAs(harness, staffUser);
    const view = await render();
    flushStart(list([user('a@demo.test', { actions: { canDisable: false, canAssignRoles: true } })]));
    await view.detect();

    expect(view.button('Roles')).toBeUndefined();
  });

  describe('layout', () => {
    it('has the title row with Add staff user as the filled main action, the filters on one card and the list with paging on another', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      flushStart(list([user('ann@demo.test')], { actions: { canCreate: true } }));
      await view.detect();
      const layout = layoutOf(view.element);

      expect(layout.title).toBe('Users');
      expect(textOf(layout.mainAction)).toBe('Add staff user');
      expect(iconOf(layout.mainAction)).toBe('person_add');
      expect(isFilled(layout.mainAction)).toBe(true);
      expect(layout.filters?.querySelector('[data-filter="q"]')).not.toBeNull();
      expect(layout.filters?.querySelector('app-lookup-select[data-filter="status"]')).not.toBeNull();
      expect(layout.filters?.querySelector('mat-select[data-filter="role"]')).not.toBeNull();
      expect(layout.list?.querySelector('table')).not.toBeNull();
      expect(layout.list?.querySelector('.paging .range')).not.toBeNull();
      expect(layout.list?.querySelector('[data-filter="size"]')).not.toBeNull();
    });

    it('gives actions their icons, with Disable in the error color', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      flushStart(list([user('ann@demo.test')]));
      await view.detect();

      expect(iconOf(view.element.querySelector('button[aria-label="Search email"]'))).toBe('search');
      expect(iconOf(view.button('Previous'))).toBe('chevron_left');
      expect(iconOf(view.button('Next'))).toBe('chevron_right');
      expect(iconOf(view.button('Disable'))).toBe('block');
      expect(view.button('Disable')?.classList.contains('danger')).toBe(true);
    });

    it('shows the empty message and Clear filters inside the list card', async () => {
      await loadAs(harness, staffUser);
      const view = await render();
      flushStart(list([]));
      await view.detect();

      expect(layoutOf(view.element).list?.textContent).toContain('No users match these filters.');
      expect(layoutOf(view.element).list?.querySelector('button')?.textContent).toContain('Clear filters');
    });

    it('keeps the title row while loading or failing, with the message inside a card', async () => {
      await loadAs(harness, staffUser);
      const view = await render();

      expect(layoutOf(view.element).title).toBe('Users');
      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();

      listRequest().flush({}, { status: 500, statusText: 'Error' });
      harness.http.expectOne(RolesApi.url);
      harness.http.expectOne((request) => request.url === LookupsApi.valuesUrl('staff-status'));
      await view.detect();

      expect(layoutOf(view.element).title).toBe('Users');
      expect(layoutOf(view.element).list?.textContent).toContain('Users could not be loaded.');
      expect(iconOf(view.button('Try again'))).toBe('refresh');
    });
  });

  describe('disable', () => {
    async function confirmDisable(confirmed: boolean) {
      await loadAs(harness, staffUser);
      const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(confirmed) } as never);
      const snack = vi.spyOn(TestBed.inject(MatSnackBar), 'open');
      const view = await render();
      flushStart(list([user('bob@demo.test')]));
      await view.detect();
      view.button('Disable')?.click();
      return { open, snack };
    }

    it('asks for confirmation with the email and sends nothing when cancelled', async () => {
      const { open } = await confirmDisable(false);

      expect(open.mock.calls[0]?.[1]).toEqual({
        data: { title: 'Disable user', text: 'Disable bob@demo.test? They will lose access to the backoffice.', confirm: 'Disable', destructive: true },
      });
      harness.http.expectNone(() => true);
    });

    it('disables, reloads and confirms', async () => {
      const { snack } = await confirmDisable(true);

      harness.http.expectOne('/api/identity/users/bob%40demo.test/disable').flush(null, { status: 204, statusText: 'No Content' });
      await new Promise((resolve) => setTimeout(resolve));
      TestBed.tick();

      expect(snack).toHaveBeenCalledWith('bob@demo.test disabled.', undefined, expect.objectContaining({ duration: 5000 }));
      listRequest();
    });

    it.each([
      ['cannot-disable-self', "You can't disable your own account."],
      ['something-else', 'The user could not be disabled.'],
    ])('shows %s without reloading', async (code, message) => {
      const { snack } = await confirmDisable(true);

      harness.http
        .expectOne('/api/identity/users/bob%40demo.test/disable')
        .flush({ type: 'https://tools.ietf.org/html/rfc9110#section-15.5.10', title: 'Conflict', status: 409, code }, { status: 409, statusText: 'Conflict' });

      expect(snack).toHaveBeenCalledWith(message, undefined, expect.objectContaining({ duration: 5000 }));
      harness.http.expectNone((request) => request.url === UsersApi.url);
    });
  });
});
