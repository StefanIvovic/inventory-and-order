import { TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { BACKGROUND } from '../loading/loading.interceptor';
import { LookupsApi } from '../lookups/lookups-api';
import { SessionHarness, loadAs, setUpSession, staffUser } from '../session/testing/session-harness';
import { inventoryService } from '../warehouses/warehouses-api';
import { AdjustDialog, AdjustDialogData } from './adjust-dialog';
import { StockApi } from './stock-api';

const data: AdjustDialogData = { productId: 'p-1', warehouseId: 'w-1', sku: 'MUG', productName: 'Mug', warehouseCode: 'MAIN', onHand: 10 };
const adjustmentsUrl = `${StockApi.url}/adjustments`;
const reasonsUrl = LookupsApi.valuesUrl('adjustment-reason', inventoryService);
const reasons = [
  { id: 'r1', code: 'damaged', name: 'Broken' },
  { id: 'r2', code: 'count-correction', name: 'Recount' },
];

describe('AdjustDialog', () => {
  let harness: SessionHarness;
  let closed: unknown[];
  let keys: number;

  beforeEach(async () => {
    closed = [];
    keys = 0;
    vi.spyOn(crypto, 'randomUUID').mockImplementation(() => `00000000-0000-4000-8000-00000000000${++keys}` as `${string}-${string}-${string}-${string}-${string}`);
    TestBed.overrideProvider(MatDialogRef, { useValue: { close: (value: unknown) => closed.push(value), disableClose: false } });
    TestBed.overrideProvider(MAT_DIALOG_DATA, { useValue: data });
    harness = setUpSession();
    await loadAs(harness, staffUser);
  });

  afterEach(() => harness.http.verify());

  function render() {
    const fixture = TestBed.createComponent(AdjustDialog);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const settle = async () => {
      for (let tick = 0; tick < 3; tick++) {
        fixture.detectChanges();
        await fixture.whenStable();
      }
    };
    const quantity = () => element.querySelector<HTMLInputElement>('input[data-field="quantity"]')!;
    const type = async (value: string) => {
      quantity().value = value;
      quantity().dispatchEvent(new Event('input'));
      quantity().dispatchEvent(new Event('blur'));
      await settle();
    };
    const reasonOptions = async () => {
      element.querySelector<HTMLElement>('mat-select[data-field="reason"] .mat-mdc-select-trigger')?.click();
      await settle();
      const texts = Array.from(document.querySelectorAll<HTMLElement>('mat-option')).map((option) => option.textContent?.trim());
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      await settle();
      return texts;
    };
    const pickReason = async (text: string) => {
      element.querySelector<HTMLElement>('mat-select[data-field="reason"] .mat-mdc-select-trigger')?.click();
      await settle();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((option) => option.textContent?.trim() === text)?.click();
      await settle();
    };
    const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => candidate.textContent?.trim() === text);
    const errorUnderQuantity = () => quantity().closest('mat-form-field')?.querySelector('mat-error')?.textContent?.trim();
    const topError = () => element.querySelector('[role="alert"]')?.textContent?.trim();
    const after = () => element.querySelector('.after')?.textContent?.trim();
    const save = async () => {
      button('Adjust')?.click();
      await settle();
    };
    return { element, settle, quantity, type, reasonOptions, pickReason, button, errorUnderQuantity, topError, after, save };
  }

  type View = ReturnType<typeof render>;

  async function opened(): Promise<View> {
    const view = render();
    const names = harness.http.expectOne((request) => request.url === reasonsUrl);
    expect(names.request.context.get(BACKGROUND)).toBe(true);
    names.flush({ items: reasons, nextCursor: null });
    await view.settle();
    return view;
  }

  function adjustment(): TestRequest {
    return harness.http.expectOne(adjustmentsUrl);
  }

  it('names the product, the warehouse and the current on-hand', async () => {
    const view = await opened();

    expect(view.element.querySelector('h2')?.textContent?.trim()).toBe('Adjust MUG in MAIN');
    expect(view.element.textContent).toContain('Mug');
    expect(view.element.textContent).toContain('On hand now: 10');
  });

  it("offers the reasons from Inventory's list", async () => {
    const view = await opened();

    expect(await view.reasonOptions()).toEqual(['Broken', 'Recount']);
  });

  it('says when the reasons cannot be loaded and cannot be saved', async () => {
    const view = render();
    harness.http.expectOne((request) => request.url === reasonsUrl).flush({}, { status: 500, statusText: 'Error' });
    await view.settle();
    await view.type('-3');

    expect(view.element.textContent).toContain('The reasons could not be loaded.');
    view.button('Try again')?.click();
    harness.http.expectOne((request) => request.url === reasonsUrl).flush({ items: reasons, nextCursor: null });
    await view.settle();
    expect(await view.reasonOptions()).toEqual(['Broken', 'Recount']);
  });

  it.each([
    ['-3', 'On hand after: 7'],
    ['+5', 'On hand after: 15'],
    ['5', 'On hand after: 15'],
    ['-12', 'On hand after: -2'],
  ])('shows the on-hand after %s', async (value, text) => {
    const view = await opened();
    await view.type(value);

    expect(view.after()).toBe(text);
  });

  it.each(['', '0', '-0', '2.5', 'abc', '--3'])('checks the quantity %j before sending', async (value) => {
    const view = await opened();
    await view.pickReason('Broken');
    await view.type(value);

    expect(view.errorUnderQuantity()).toBe('Enter a whole number other than zero, negative to remove stock.');
    expect(view.button('Adjust')?.disabled).toBe(true);
  });

  it('cannot be saved until a reason is chosen', async () => {
    const view = await opened();
    await view.type('-3');

    expect(view.button('Adjust')?.disabled).toBe(true);
  });

  it('adjusts with a new idempotency key and closes with what changed', async () => {
    const view = await opened();
    await view.type(' -3 ');
    await view.pickReason('Broken');
    await view.save();

    const request = adjustment();
    expect(request.request.body).toEqual({ productId: 'p-1', warehouseId: 'w-1', quantity: -3, reason: 'damaged' });
    expect(request.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000001');
    request.flush({ entryId: 'e-1', onHand: 7 }, { status: 201, statusText: 'Created' });
    await view.settle();

    expect(closed).toEqual([{ sku: 'MUG', warehouseCode: 'MAIN', quantity: -3, onHand: 7 }]);
  });

  it('reuses the key when the same adjustment is tried again, and takes a new one when it changes', async () => {
    const view = await opened();
    await view.type('-3');
    await view.pickReason('Broken');
    await view.save();
    adjustment().flush({}, { status: 500, statusText: 'Error' });
    await view.settle();
    expect(view.topError()).toBe('The stock could not be adjusted. Please try again.');

    await view.save();
    const again = adjustment();
    expect(again.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000001');
    again.flush({}, { status: 500, statusText: 'Error' });
    await view.settle();

    await view.pickReason('Recount');
    await view.save();
    const changed = adjustment();
    expect(changed.request.headers.get('Idempotency-Key')).toBe('00000000-0000-4000-8000-000000000002');
    changed.flush({ entryId: 'e-2', onHand: 7 }, { status: 201, statusText: 'Created' });
    await view.settle();
  });

  it('shows stock-below-zero with the service message at the top', async () => {
    const view = await opened();
    await view.type('-12');
    await view.pickReason('Broken');
    await view.save();

    adjustment().flush(
      { status: 422, code: 'stock-below-zero', detail: 'The adjustment would take the stock below zero.' },
      { status: 422, statusText: 'Unprocessable' },
    );
    await view.settle();

    expect(view.topError()).toBe('The adjustment would take the stock below zero.');
    expect(closed).toEqual([]);
  });

  it('shows a quantity error from the service under the quantity and others at the top', async () => {
    const view = await opened();
    await view.type('-3');
    await view.pickReason('Broken');
    await view.save();

    adjustment().flush({ code: 'validation-failed', errors: { quantity: ['Too large.'], reason: ['Unknown reason.'] } }, { status: 400, statusText: 'Bad Request' });
    await view.settle();

    expect(view.errorUnderQuantity()).toBe('Too large.');
    expect(view.topError()).toBe('Unknown reason.');
  });
});
