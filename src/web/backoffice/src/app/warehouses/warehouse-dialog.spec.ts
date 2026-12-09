import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { WarehouseDialog, WarehouseDialogData } from './warehouse-dialog';
import { WarehouseItem, WarehousesApi } from './warehouses-api';

const item: WarehouseItem = {
  id: 'w-1',
  code: 'MAIN',
  name: 'Main warehouse',
  address: '1 Dock Road',
  status: 'active',
  actions: { canEdit: true, canDeactivate: true },
};

type Field = 'code' | 'name' | 'address';

describe('WarehouseDialog', () => {
  let harness: SessionHarness;
  let closed: unknown[];

  async function setUp(data: WarehouseDialogData) {
    closed = [];
    TestBed.overrideProvider(MatDialogRef, { useValue: { close: (value: unknown) => closed.push(value), disableClose: false } });
    TestBed.overrideProvider(MAT_DIALOG_DATA, { useValue: data });
    harness = setUpSession();
    await loadAs(harness, staffUser);
  }

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(WarehouseDialog);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const settle = async () => {
      for (let tick = 0; tick < 5; tick++) {
        fixture.detectChanges();
        await fixture.whenStable();
        await new Promise((resolve) => setTimeout(resolve, 0));
      }

      fixture.detectChanges();
    };
    const input = (name: Field) => element.querySelector<HTMLInputElement | HTMLTextAreaElement>(`[data-field="${name}"]`)!;
    const type = (name: Field, value: string) => {
      const field = input(name);
      field.value = value;
      field.dispatchEvent(new Event('input'));
      field.dispatchEvent(new Event('blur'));
    };
    const fill = async (values: Partial<Record<Field, string>>) => {
      const all = { code: 'EAST', name: 'East hub', address: '2 Quay', ...values };
      for (const [name, value] of Object.entries(all)) {
        if (!input(name as Field).readOnly) {
          type(name as Field, value);
        }
      }
      await settle();
    };
    const saveButton = () => element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    const save = async () => {
      saveButton().click();
      await settle();
    };
    const errorsUnder = (name: Field) =>
      Array.from(input(name).closest('mat-form-field')?.querySelectorAll('mat-error') ?? []).map((error) => error.textContent?.trim());
    const topError = () => element.querySelector('[role="alert"]')?.textContent?.trim();
    const title = () => element.querySelector('h2')?.textContent?.trim();
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === text);
    return { element, settle, input, type, fill, saveButton, save, errorsUnder, topError, title, button };
  }

  async function opened(data: WarehouseDialogData = { id: null }) {
    await setUp(data);
    const view = render();
    if (data.id) {
      harness.http.expectOne(`${WarehousesApi.url}/${data.id}`).flush(item);
    }

    await view.settle();
    return view;
  }

  describe('create', () => {
    it('opens empty with every field editable and nothing loaded', async () => {
      const view = await opened();

      expect(view.title()).toBe('Create warehouse');
      expect(['code', 'name', 'address'].map((name) => view.input(name as Field).value)).toEqual(['', '', '']);
      expect(view.input('code').readOnly).toBe(false);
      expect(view.saveButton().textContent?.trim()).toBe('Create');
    });

    it.each([
      ['code', '', 'Required.'],
      ['code', 'has space', 'Use 1–32 letters, digits, dots, hyphens or underscores.'],
      ['code', 'x'.repeat(33), 'Use 1–32 letters, digits, dots, hyphens or underscores.'],
      ['name', '', 'Required.'],
      ['name', 'x'.repeat(201), 'At most 200 characters.'],
      ['address', '  ', 'Required.'],
      ['address', 'x'.repeat(501), 'At most 500 characters.'],
    ] as [Field, string, string][])('checks %s = %j before sending', async (field, value, message) => {
      const view = await opened();
      await view.fill({ [field]: value });

      expect(view.errorsUnder(field)).toContain(message);
      expect(view.saveButton().disabled).toBe(true);
    });

    it('sends the trimmed fields and closes with the code', async () => {
      const view = await opened();
      await view.fill({ code: ' EAST-1 ', name: '  East hub ', address: ' 2 Quay ' });
      await view.save();

      const request = harness.http.expectOne(WarehousesApi.url);
      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ code: 'EAST-1', name: 'East hub', address: '2 Quay' });
      request.flush({ ...item, id: 'w-9', code: 'EAST-1' }, { status: 201, statusText: 'Created' });
      await view.settle();

      expect(closed).toEqual(['EAST-1']);
    });

    it('shows the service field errors under their fields and the others at the top', async () => {
      const view = await opened();
      await view.fill({});
      await view.save();

      harness.http
        .expectOne(WarehousesApi.url)
        .flush({ code: 'validation-failed', errors: { address: ['Too long.'], other: ['Something else.'] } }, { status: 400, statusText: 'Bad Request' });
      await view.settle();

      expect(view.errorsUnder('address')).toContain('Too long.');
      expect(view.topError()).toContain('Something else.');
      expect(closed).toEqual([]);
    });

    it('shows a taken code with the service message at the top', async () => {
      const view = await opened();
      await view.fill({});
      await view.save();

      harness.http
        .expectOne(WarehousesApi.url)
        .flush({ status: 409, code: 'warehouse-code-taken', detail: 'Another warehouse already uses this code.' }, { status: 409, statusText: 'Conflict' });
      await view.settle();

      expect(view.topError()).toBe('Another warehouse already uses this code.');
      expect(closed).toEqual([]);
    });

    it('shows a generic message when the service gives none', async () => {
      const view = await opened();
      await view.fill({});
      await view.save();

      harness.http.expectOne(WarehousesApi.url).flush({}, { status: 500, statusText: 'Error' });
      await view.settle();

      expect(view.topError()).toBe('The warehouse could not be saved. Please try again.');
    });
  });

  describe('edit', () => {
    it('loads the warehouse and prefills it, with the code read-only', async () => {
      const view = await opened({ id: 'w-1' });

      expect(view.title()).toBe('Edit warehouse');
      expect(view.input('code').value).toBe('MAIN');
      expect(view.input('code').readOnly).toBe(true);
      expect(view.input('name').value).toBe('Main warehouse');
      expect(view.input('address').value).toBe('1 Dock Road');
      expect(view.saveButton().textContent?.trim()).toBe('Save');
    });

    it('says when the warehouse cannot be loaded and tries again', async () => {
      await setUp({ id: 'w-1' });
      const view = render();
      harness.http.expectOne(`${WarehousesApi.url}/w-1`).flush({}, { status: 500, statusText: 'Error' });
      await view.settle();

      expect(view.element.textContent).toContain('The warehouse could not be loaded.');
      view.button('Try again')?.click();
      harness.http.expectOne(`${WarehousesApi.url}/w-1`).flush(item);
      await view.settle();
      expect(view.input('name').value).toBe('Main warehouse');
    });

    it('sends the changes without the code and closes with the code', async () => {
      const view = await opened({ id: 'w-1' });
      view.type('address', ' 3 Dock Road ');
      await view.settle();
      await view.save();

      const request = harness.http.expectOne(`${WarehousesApi.url}/w-1`);
      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ name: 'Main warehouse', address: '3 Dock Road' });
      request.flush({ ...item, address: '3 Dock Road' });
      await view.settle();

      expect(closed).toEqual(['MAIN']);
    });

    it('shows an inactive warehouse conflict with the service message at the top', async () => {
      const view = await opened({ id: 'w-1' });
      await view.save();

      harness.http
        .expectOne(`${WarehousesApi.url}/w-1`)
        .flush({ status: 409, code: 'warehouse-inactive', detail: 'The warehouse is inactive.' }, { status: 409, statusText: 'Conflict' });
      await view.settle();

      expect(view.topError()).toBe('The warehouse is inactive.');
      expect(closed).toEqual([]);
    });
  });
});
