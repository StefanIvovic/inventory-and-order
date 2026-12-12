import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { ConfirmDialog } from './confirm-dialog';

describe('ConfirmDialog', () => {
  let closed: unknown[];

  beforeEach(() => {
    closed = [];
    TestBed.configureTestingModule({
      providers: [
        { provide: MAT_DIALOG_DATA, useValue: { title: 'Disable user', text: 'Disable a@b.test?', confirm: 'Disable' } },
        { provide: MatDialogRef, useValue: { close: (value: unknown) => closed.push(value) } },
      ],
    });
  });

  function render(): HTMLElement {
    const fixture = TestBed.createComponent(ConfirmDialog);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  const button = (element: HTMLElement, text: string) =>
    Array.from(element.querySelectorAll('button')).find((candidate) => candidate.textContent?.trim() === text)!;

  it('shows the title, the text and the confirm label', () => {
    const element = render();

    expect(element.textContent).toContain('Disable user');
    expect(element.textContent).toContain('Disable a@b.test?');
    expect(button(element, 'Disable')).toBeDefined();
  });

  it.each([
    ['Disable', true],
    ['Cancel', false],
  ])('%s closes with %s', (text, result) => {
    const element = render();

    button(element, text).click();

    expect(closed).toEqual([result]);
  });

  it('makes a destructive confirmation a filled button in the error color, and others plain filled', () => {
    TestBed.overrideProvider(MAT_DIALOG_DATA, { useValue: { title: 'Disable user', text: 'Disable a@b.test?', confirm: 'Disable', destructive: true } });
    const destructive = button(render(), 'Disable');

    expect(destructive.getAttribute('matbutton')).toBe('filled');
    expect(destructive.classList.contains('danger')).toBe(true);
  });

  it('keeps an ordinary confirmation in the main color', () => {
    const ordinary = button(render(), 'Disable');

    expect(ordinary.getAttribute('matbutton')).toBe('filled');
    expect(ordinary.classList.contains('danger')).toBe(false);
  });
});
