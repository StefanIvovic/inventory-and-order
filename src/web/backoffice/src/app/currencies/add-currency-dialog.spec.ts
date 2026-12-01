import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { AddCurrencyDialog } from './add-currency-dialog';
import { CurrenciesApi } from './currencies-api';

type Field = 'code' | 'name' | 'minorUnits';

describe('AddCurrencyDialog', () => {
  let harness: SessionHarness;
  let closed: unknown[];

  beforeEach(async () => {
    closed = [];
    TestBed.overrideProvider(MatDialogRef, { useValue: { close: (value: unknown) => closed.push(value), disableClose: false } });
    harness = setUpSession();
    await loadAs(harness, staffUser);
  });

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(AddCurrencyDialog);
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
    const input = (name: Field) => element.querySelector<HTMLInputElement>(`input[data-field="${name}"]`)!;
    const type = (name: Field, value: string) => {
      const field = input(name);
      field.value = value;
      field.dispatchEvent(new Event('input'));
      field.dispatchEvent(new Event('blur'));
    };
    const fill = async (values: Partial<Record<Field, string>>) => {
      const all = { code: 'CHF', name: 'Swiss franc', minorUnits: '2', ...values };
      for (const [name, value] of Object.entries(all)) {
        type(name as Field, value);
      }
      await settle();
    };
    const addButton = () => element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    const errorsUnder = (name: Field) =>
      Array.from(input(name).closest('mat-form-field')?.querySelectorAll('mat-error') ?? []).map((error) => error.textContent?.trim());
    const topError = () => element.querySelector('[role="alert"]')?.textContent?.trim();
    return { element, settle, input, type, fill, addButton, errorsUnder, topError };
  }

  it('starts with two decimals', () => {
    const view = render();

    expect(view.input('minorUnits').value).toBe('2');
  });

  it.each([
    ['code', 'CH', 'Use three letters.'],
    ['code', 'C1F', 'Use three letters.'],
    ['code', '', 'Required.'],
    ['name', '', 'Required.'],
    ['name', 'x'.repeat(101), 'At most 100 characters.'],
    ['minorUnits', '', 'Required.'],
    ['minorUnits', '5', 'Use a whole number from 0 to 4.'],
    ['minorUnits', '1.5', 'Use a whole number from 0 to 4.'],
  ] as [Field, string, string][])('checks %s = %j before sending', async (field, value, message) => {
    const view = render();
    await view.fill({ [field]: value });

    expect(view.errorsUnder(field)).toContain(message);
    expect(view.addButton().disabled).toBe(true);
  });

  it('upper-cases the code as it is typed and sends the trimmed fields, then closes with the code', async () => {
    const view = render();
    await view.fill({ code: 'chf', name: '  Swiss franc ', minorUnits: '2' });

    expect(view.input('code').value).toBe('CHF');
    view.addButton().click();
    await view.settle();

    const request = harness.http.expectOne(CurrenciesApi.url);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ code: 'CHF', name: 'Swiss franc', minorUnits: 2 });
    request.flush(null, { status: 201, statusText: 'Created' });
    await view.settle();

    expect(closed).toEqual(['CHF']);
  });

  it('puts currency-exists on the code with the service message', async () => {
    const view = render();
    await view.fill({});
    view.addButton().click();
    await view.settle();

    harness.http
      .expectOne(CurrenciesApi.url)
      .flush({ status: 409, code: 'currency-exists', detail: 'The tenant already has this currency.' }, { status: 409, statusText: 'Conflict' });
    await view.settle();

    expect(view.errorsUnder('code')).toContain('The tenant already has this currency.');
    expect(closed).toEqual([]);
  });

  it('shows the service field errors under their fields and the others at the top', async () => {
    const view = render();
    await view.fill({});
    view.addButton().click();
    await view.settle();

    harness.http
      .expectOne(CurrenciesApi.url)
      .flush({ code: 'validation-failed', errors: { name: ['Name is odd.'], minorUnits: ['Too many.'], other: ['Odd.'] } }, { status: 400, statusText: 'Bad Request' });
    await view.settle();

    expect(view.errorsUnder('name')).toContain('Name is odd.');
    expect(view.errorsUnder('minorUnits')).toContain('Too many.');
    expect(view.topError()).toContain('Odd.');
  });

  it('shows a generic message when the service gives none', async () => {
    const view = render();
    await view.fill({});
    view.addButton().click();
    await view.settle();

    harness.http.expectOne(CurrenciesApi.url).flush({}, { status: 500, statusText: 'Error' });
    await view.settle();

    expect(view.topError()).toBe('The currency could not be added. Please try again.');
  });
});
