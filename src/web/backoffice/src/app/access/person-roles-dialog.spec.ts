import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { UserRoles } from './access-api';
import { AccessService } from './access-services';
import { PersonRolesDialog, PersonRolesDialogData } from './person-roles-dialog';
import { inventory, inventoryRoles, product, productRoles, warehouse, warehouseRoles } from './testing/access-fixtures';

const person = { id: 'u-9', email: 'clerk@demo.test' };
const notKnown = "This service doesn't know this person yet. Someone added moments ago can take a few seconds to appear.";

describe('PersonRolesDialog', () => {
  let harness: SessionHarness;
  let closed: unknown[];

  async function setUp(data: PersonRolesDialogData) {
    closed = [];
    TestBed.overrideProvider(MatDialogRef, { useValue: { close: (value: unknown) => closed.push(value) } });
    TestBed.overrideProvider(MAT_DIALOG_DATA, { useValue: data });
    harness = setUpSession();
    await loadAs(harness, staffUser);
  }

  const both: PersonRolesDialogData = {
    person,
    sections: [
      { service: product, roles: productRoles.roles },
      { service: inventory, roles: inventoryRoles.roles },
    ],
  };

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(PersonRolesDialog);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const detect = () => fixture.detectChanges();
    const section = (label: string) => element.querySelector<HTMLElement>(`section[data-service="${label}"]`)!;
    const switchOf = (label: string, role: string) => section(label).querySelector<HTMLButtonElement>(`mat-slide-toggle[data-role="${role}"] button[role="switch"]`)!;
    const isOn = (label: string, role: string) => switchOf(label, role).getAttribute('aria-checked') === 'true';
    const flip = (label: string, role: string) => {
      switchOf(label, role).click();
      detect();
    };
    const alert = (label: string) => section(label).querySelector('[role="alert"]')?.textContent?.trim();
    const button = (label: string, text: string) => Array.from(section(label).querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === text);
    const close = () => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === 'Close')!.click();
    return { element, detect, section, switchOf, isOn, flip, alert, button, close };
  }

  function rolesOf(service: AccessService): TestRequest {
    return harness.http.expectOne(`${service.url}/users/u-9/roles`);
  }

  function held(roles: string[], canAssignRoles = true): UserRoles {
    return { id: 'u-9', email: 'clerk@demo.test', roles, actions: { canAssignRoles } };
  }

  function roleUrl(service: AccessService, role: string) {
    return `${service.url}/users/u-9/roles/${role}`;
  }

  it('shows a section for each service with every role, what it allows, and the held ones on', async () => {
    await setUp(both);
    const view = render();

    rolesOf(product).flush(held(['product.viewer']));
    rolesOf(inventory).flush(held(['inventory.operator', 'inventory.viewer']));
    view.detect();

    expect(view.element.querySelector('h2')?.textContent).toContain('Roles for clerk@demo.test');
    expect(view.section('Product').querySelector('h3')?.textContent?.trim()).toBe('Product');
    expect(Array.from(view.section('Inventory').querySelectorAll('mat-slide-toggle')).map((toggle) => toggle.textContent?.trim())).toEqual(['Manager', 'Operator', 'Viewer']);
    expect(view.section('Inventory').textContent).toContain('Manage stock');
    expect(view.isOn('Product', 'product.viewer')).toBe(true);
    expect(view.isOn('Product', 'product.administrator')).toBe(false);
    expect(view.isOn('Inventory', 'inventory.operator')).toBe(true);
    expect(view.isOn('Inventory', 'inventory.manager')).toBe(false);
  });

  it('sends each switch to its own service only, and holds it while saving', async () => {
    await setUp(both);
    const view = render();
    rolesOf(product).flush(held([]));
    rolesOf(inventory).flush(held(['inventory.viewer']));
    view.detect();

    view.flip('Product', 'product.viewer');
    expect(view.switchOf('Product', 'product.viewer').disabled).toBe(true);
    const assign = harness.http.expectOne(roleUrl(product, 'product.viewer'));
    expect(assign.request.method).toBe('PUT');
    harness.http.expectNone((request) => request.url.startsWith(inventory.url));
    assign.flush(null, { status: 204, statusText: 'No Content' });
    view.detect();
    expect(view.switchOf('Product', 'product.viewer').disabled).toBe(false);
    expect(view.isOn('Product', 'product.viewer')).toBe(true);

    view.flip('Inventory', 'inventory.viewer');
    const remove = harness.http.expectOne(roleUrl(inventory, 'inventory.viewer'));
    expect(remove.request.method).toBe('DELETE');
    remove.flush(null, { status: 204, statusText: 'No Content' });
    view.detect();
    expect(view.isOn('Inventory', 'inventory.viewer')).toBe(false);

    view.close();
    expect(closed).toEqual([true]);
  });

  it('closes with no change when nothing changed', async () => {
    await setUp(both);
    const view = render();
    rolesOf(product).flush(held([]));
    rolesOf(inventory).flush(held([]));
    view.detect();

    view.close();
    expect(closed).toEqual([false]);
  });

  it.each([
    [409, { status: 409, code: 'cannot-remove-own-manager', detail: 'You cannot remove the Manager role from yourself.' }, 'You cannot remove the Manager role from yourself.'],
    [403, { status: 403, code: 'permission-denied' }, 'You can no longer assign roles here.'],
    [404, { status: 404, code: 'not-found' }, notKnown],
    [500, {}, 'The role could not be changed.'],
  ])('a %s refusal shows its message and the switch goes back', async (status, body, message) => {
    await setUp(both);
    const view = render();
    rolesOf(product).flush(held([]));
    rolesOf(inventory).flush(held(['inventory.manager']));
    view.detect();

    view.flip('Inventory', 'inventory.manager');
    harness.http.expectOne(roleUrl(inventory, 'inventory.manager')).flush(body, { status, statusText: 'Error' });
    view.detect();

    expect(view.alert('Inventory')).toBe(message);
    expect(view.alert('Product')).toBeUndefined();
    expect(view.isOn('Inventory', 'inventory.manager')).toBe(true);
    expect(view.switchOf('Inventory', 'inventory.manager').disabled).toBe(false);
  });

  it('offers to try again when the service does not know the person yet', async () => {
    await setUp(both);
    const view = render();
    rolesOf(product).flush(held([]));
    rolesOf(inventory).flush({ status: 404, code: 'not-found' }, { status: 404, statusText: 'Not Found' });
    view.detect();

    expect(view.alert('Inventory')).toBe(notKnown);
    expect(view.section('Inventory').querySelector('mat-slide-toggle')).toBeNull();

    view.button('Inventory', 'Try again')!.click();
    rolesOf(inventory).flush(held(['inventory.viewer']));
    view.detect();
    expect(view.isOn('Inventory', 'inventory.viewer')).toBe(true);
  });

  it('keeps the other services working when one fails, and offers to try again', async () => {
    await setUp(both);
    const view = render();
    rolesOf(product).flush({}, { status: 500, statusText: 'Error' });
    rolesOf(inventory).flush(held([]));
    view.detect();

    expect(view.alert('Product')).toBe('Product is unavailable.');
    view.flip('Inventory', 'inventory.viewer');
    harness.http.expectOne(roleUrl(inventory, 'inventory.viewer')).flush(null, { status: 204, statusText: 'No Content' });
    view.detect();
    expect(view.isOn('Inventory', 'inventory.viewer')).toBe(true);

    view.button('Product', 'Try again')!.click();
    rolesOf(product).flush(held(['product.viewer']));
    view.detect();
    expect(view.isOn('Product', 'product.viewer')).toBe(true);
  });

  it('says when the user can no longer assign roles in a service', async () => {
    await setUp(both);
    const view = render();
    rolesOf(product).flush({ status: 403, code: 'permission-denied' }, { status: 403, statusText: 'Forbidden' });
    rolesOf(inventory).flush(held([]));
    view.detect();

    expect(view.alert('Product')).toBe('You can no longer assign roles here.');
  });

  it('lets only held roles be changed for a disabled person', async () => {
    await setUp(both);
    const view = render();
    rolesOf(product).flush(held([], false));
    rolesOf(inventory).flush(held(['inventory.viewer'], false));
    view.detect();

    expect(view.switchOf('Inventory', 'inventory.viewer').disabled).toBe(false);
    expect(view.switchOf('Inventory', 'inventory.manager').disabled).toBe(true);
    expect(view.switchOf('Product', 'product.viewer').disabled).toBe(true);
  });

  it("works for a service added to the list, with its own role names and refusal text", async () => {
    await setUp({ person, sections: [{ service: warehouse, roles: warehouseRoles.roles }] });
    const view = render();
    rolesOf(warehouse).flush(held([]));
    view.detect();

    expect(view.section('Warehouse').textContent).toContain('Keeper');
    view.flip('Warehouse', 'warehouse.keeper');
    harness.http
      .expectOne(roleUrl(warehouse, 'warehouse.keeper'))
      .flush({ status: 409, code: 'bins-locked', detail: 'Bins are locked for stocktaking.' }, { status: 409, statusText: 'Conflict' });
    view.detect();
    expect(view.alert('Warehouse')).toBe('Bins are locked for stocktaking.');
  });
});
