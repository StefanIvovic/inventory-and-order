import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatDialog } from '@angular/material/dialog';
import { of } from 'rxjs';
import { Router } from '@angular/router';
import { BreadcrumbService } from '../layout/breadcrumb.service';
import { RoleList } from '../roles/roles-api';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { AccessPage } from './access-page';
import { PersonRolesDialog } from './person-roles-dialog';
import { AccessService, AccessServices } from './access-services';
import { forbidden, identity, identityRoles, inventory, inventoryRoles, member, product, productRoles, warehouse, warehouseRoles } from './testing/access-fixtures';
import { iconOf, layoutOf } from '../testing/layout';
import { textOf } from '../testing/text';

const platformAdmin = { ...staffUser, userType: 'platform' as const, tenantId: null };

describe('AccessPage', () => {
  let harness: SessionHarness;

  beforeEach(() => {
    use([identity, product, inventory]);
  });

  afterEach(() => harness.http.verify());

  function use(services: AccessService[]) {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [{ provide: AccessServices, useValue: services }] });
    harness = setUpSession();
  }

  function render() {
    const fixture = TestBed.createComponent(AccessPage);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const detect = async () => {
      for (let turn = 0; turn < 3; turn++) {
        fixture.detectChanges();
        await new Promise((resolve) => setTimeout(resolve));
      }
    };
    const tabs = () => Array.from(element.querySelectorAll('[role="tab"]')).map((tab) => tab.textContent?.trim());
    const openTab = async (label: string) => {
      Array.from(element.querySelectorAll<HTMLElement>('[role="tab"]'))
        .find((tab) => tab.textContent?.trim() === label)!
        .click();
      await detect();
    };
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text);
    return { fixture, element, detect, tabs, openTab, button };
  }

  function rolesOf(service: AccessService): TestRequest {
    return harness.http.expectOne(`${service.url}/roles`);
  }

  function answer(request: TestRequest, roles: RoleList | number) {
    if (typeof roles === 'number') {
      request.flush(roles === 403 ? forbidden : {}, { status: roles, statusText: 'Error' });
    } else {
      request.flush(roles);
    }
  }

  function staffOf(service: AccessService): TestRequest {
    TestBed.tick();
    return harness.http.expectOne((request) => request.url === `${service.url}/staff`);
  }

  it('is not available to the platform admin and asks for nothing', async () => {
    await loadAs(harness, platformAdmin);
    const view = render();

    expect(view.element.textContent).toContain("This page isn't available to you.");
    harness.http.expectNone(() => true);
  });

  it('asks every service for its roles at once and shows a tab where the user may assign roles', async () => {
    await loadAs(harness, staffUser);
    const view = render();

    const requests = [rolesOf(identity), rolesOf(product), rolesOf(inventory)];
    answer(requests[0]!, identityRoles);
    answer(requests[1]!, { ...productRoles, canAssign: false });
    answer(requests[2]!, inventoryRoles);
    await view.detect();

    expect(view.tabs()).toEqual(['Identity', 'Inventory']);
    staffOf(identity).flush({ items: [member('ann@demo.test', ['identity.viewer'])], nextCursor: null });
    await view.detect();
    expect(view.element.querySelector('tr[mat-row]')?.textContent).toContain('Viewer');
  });

  it('hides a service that refuses, and shows one that fails as unavailable with Try again', async () => {
    await loadAs(harness, staffUser);
    const view = render();

    answer(rolesOf(identity), 403);
    answer(rolesOf(product), 500);
    answer(rolesOf(inventory), inventoryRoles);
    await view.detect();

    expect(view.tabs()).toEqual(['Product', 'Inventory']);
    expect(view.element.textContent).toContain('Product is unavailable.');

    view.button('Try again')!.click();
    answer(rolesOf(product), productRoles);
    await view.detect();
    staffOf(product).flush({ items: [member('pat@demo.test', ['product.viewer'])], nextCursor: null });
    await view.detect();
    expect(view.element.textContent).toContain('pat@demo.test');
  });

  it('says the user has no access when no tab is left', async () => {
    await loadAs(harness, staffUser);
    const view = render();

    answer(rolesOf(identity), 403);
    answer(rolesOf(product), { ...productRoles, canAssign: false });
    answer(rolesOf(inventory), 403);
    await view.detect();

    expect(view.tabs()).toEqual([]);
    expect(view.element.textContent).toContain("You don't have access to assign roles.");
  });

  it('calls no other service when only one may be used', async () => {
    await loadAs(harness, staffUser);
    const view = render();

    answer(rolesOf(identity), 403);
    answer(rolesOf(product), 403);
    answer(rolesOf(inventory), inventoryRoles);
    await view.detect();

    expect(view.tabs()).toEqual(['Inventory']);
    staffOf(inventory).flush({ items: [], nextCursor: null });
    await view.detect();
    harness.http.expectNone((request) => !request.url.startsWith(inventory.url));
  });

  it('keeps the search text when the tab changes, and the role filter starts at Any', async () => {
    await loadAs(harness, staffUser);
    const view = render();
    answer(rolesOf(identity), identityRoles);
    answer(rolesOf(product), productRoles);
    answer(rolesOf(inventory), 403);
    await view.detect();
    staffOf(identity).flush({ items: [], nextCursor: null });
    await view.detect();

    const search = view.element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;
    search.value = 'ann';
    search.dispatchEvent(new Event('input'));
    search.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    staffOf(identity).flush({ items: [], nextCursor: null });
    await view.openTab('Product');

    const productList = staffOf(product);
    expect(productList.request.params.get('q')).toBe('ann');
    expect(productList.request.params.get('role')).toBeNull();
    productList.flush({ items: [], nextCursor: null });
    await view.detect();
    const inputs = Array.from(view.element.querySelectorAll<HTMLInputElement>('input[data-filter="q"]'));
    expect(inputs.at(-1)?.value).toBe('ann');
  });

  it('gives a working tab to a service added to the list', async () => {
    use([identity, product, inventory, warehouse]);
    await loadAs(harness, staffUser);
    const view = render();

    answer(rolesOf(identity), 403);
    answer(rolesOf(product), 403);
    answer(rolesOf(inventory), 403);
    answer(rolesOf(warehouse), warehouseRoles);
    await view.detect();

    expect(view.tabs()).toEqual(['Warehouse']);
    staffOf(warehouse).flush({ items: [member('kim@demo.test', ['warehouse.keeper'])], nextCursor: null });
    await view.detect();
    expect(view.element.querySelector('tr[mat-row]')?.textContent).toContain('Keeper');
  });

  it("opens a person with a section for every service the user may assign roles in, whichever tab they came from", async () => {
    await loadAs(harness, staffUser);
    const open = vi.spyOn(TestBed.inject(MatDialog), 'open').mockReturnValue({ afterClosed: () => of(false) } as never);
    const view = render();
    answer(rolesOf(identity), identityRoles);
    answer(rolesOf(product), 403);
    answer(rolesOf(inventory), inventoryRoles);
    await view.detect();
    staffOf(identity).flush({ items: [member('ann@demo.test')], nextCursor: null });
    await view.detect();

    view.button('Roles')!.click();

    expect(open).toHaveBeenCalledWith(PersonRolesDialog, {
      data: {
        person: { id: 'ann@demo.test', email: 'ann@demo.test' },
        sections: [
          { service: identity, roles: identityRoles.roles },
          { service: inventory, roles: inventoryRoles.roles },
        ],
      },
    });
  });

  describe('layout', () => {
    it('has the Access title row while loading, with the loading bar on a card', async () => {
      await loadAs(harness, staffUser);
      const view = render();

      expect(layoutOf(view.element).title).toBe('Access');
      expect(layoutOf(view.element).list?.querySelector('mat-progress-bar')).not.toBeNull();
      answer(rolesOf(identity), 403);
      answer(rolesOf(product), 403);
      answer(rolesOf(inventory), 403);
      await view.detect();

      expect(layoutOf(view.element).title).toBe('Access');
      expect(layoutOf(view.element).list?.textContent).toContain("You don't have access to assign roles.");
    });

    it('shows an unavailable service on a card with a Try again icon', async () => {
      await loadAs(harness, staffUser);
      const view = render();
      answer(rolesOf(identity), 403);
      answer(rolesOf(product), 500);
      answer(rolesOf(inventory), 403);
      await view.detect();

      expect(layoutOf(view.element).list?.textContent).toContain('Product is unavailable.');
      expect(iconOf(view.button('Try again'))).toBe('refresh');
    });
  });

  describe('tab in the address', () => {
    async function threeTabs(url: string) {
      await TestBed.inject(Router).navigateByUrl(url);
      await loadAs(harness, staffUser);
      const view = render();
      answer(rolesOf(identity), identityRoles);
      answer(rolesOf(product), productRoles);
      answer(rolesOf(inventory), inventoryRoles);
      await view.detect();
      return view;
    }

    function selected(element: HTMLElement): string | undefined {
      return element.querySelector('[role="tab"][aria-selected="true"]')?.textContent?.trim();
    }

    it('opens the tab named in the address', async () => {
      const view = await threeTabs('/?service=inventory');

      expect(selected(view.element)).toBe('Inventory');
      staffOf(inventory).flush({ items: [], nextCursor: null });
    });

    it('opens the first tab when the address names no tab it shows', async () => {
      const view = await threeTabs('/?service=warehouse');

      expect(selected(view.element)).toBe('Identity');
      staffOf(identity).flush({ items: [], nextCursor: null });
    });

    it('writes the chosen tab into the address and the breadcrumbs', async () => {
      const view = await threeTabs('/');
      staffOf(identity).flush({ items: [], nextCursor: null });
      expect(TestBed.inject(BreadcrumbService).tab()).toBe('Identity');

      await view.openTab('Product');
      staffOf(product).flush({ items: [], nextCursor: null });
      await view.detect();

      expect(TestBed.inject(Router).url).toBe('/?service=product');
      expect(TestBed.inject(BreadcrumbService).tab()).toBe('Product');
    });

    it('clears the tab from the breadcrumbs when the page closes', async () => {
      const view = await threeTabs('/');
      staffOf(identity).flush({ items: [], nextCursor: null });

      view.fixture.destroy();

      expect(TestBed.inject(BreadcrumbService).tab()).toBeNull();
    });
  });
});
