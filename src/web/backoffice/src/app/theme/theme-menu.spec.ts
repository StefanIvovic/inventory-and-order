import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatTooltip } from '@angular/material/tooltip';
import { By } from '@angular/platform-browser';
import { THEME_STORAGE } from './theme.service';
import { ThemeMenu } from './theme-menu';

describe('ThemeMenu', () => {
  const root = document.documentElement;

  afterEach(() => {
    root.style.colorScheme = '';
    delete root.dataset['palette'];
  });

  function open(): ComponentFixture<ThemeMenu> {
    TestBed.configureTestingModule({ providers: [{ provide: THEME_STORAGE, useValue: null }] });
    const fixture = TestBed.createComponent(ThemeMenu);
    fixture.detectChanges();
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[aria-label="Theme"]')!.click();
    fixture.detectChanges();
    return fixture;
  }

  function items(): HTMLButtonElement[] {
    return Array.from(document.querySelectorAll<HTMLButtonElement>('[role="menuitemradio"]'));
  }

  function label(candidate: HTMLElement): string {
    return candidate.querySelector('.label')?.textContent?.trim() ?? '';
  }

  it('has an icon button named Theme with a tooltip', () => {
    const fixture = open();
    const trigger = fixture.debugElement.query(By.css('button[aria-label="Theme"]'));

    expect((trigger.nativeElement as HTMLElement).querySelector('mat-icon')?.textContent?.trim()).toBe('palette');
    expect(trigger.injector.get(MatTooltip).message).toBe('Theme');
  });

  it('offers the three modes and the eight colors by name', () => {
    open();

    expect(items().map(label)).toEqual([
      'Light',
      'Dark',
      'System',
      'Azure',
      'Blue',
      'Cyan',
      'Green',
      'Violet',
      'Magenta',
      'Rose',
      'Orange',
    ]);
  });

  it('shows a swatch in each color', () => {
    open();

    const swatches = Array.from(document.querySelectorAll<HTMLElement>('.swatch')).map((swatch) => swatch.dataset['palette']);
    expect(swatches).toEqual(['azure', 'blue', 'cyan', 'green', 'violet', 'magenta', 'rose', 'orange']);
  });

  it('marks the current mode and color', () => {
    open();

    expect(items().filter((candidate) => candidate.getAttribute('aria-checked') === 'true').map(label)).toEqual([
      'System',
      'Azure',
    ]);
  });

  it('puts the check mark after the name, and each mode icon before it', () => {
    open();

    for (const candidate of items().filter((entry) => entry.getAttribute('aria-checked') === 'true')) {
      const label = candidate.querySelector('.label')!;
      const mark = candidate.querySelector('.current')!;
      expect(label.compareDocumentPosition(mark) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    }
    const system = items().find((candidate) => label(candidate) === 'System')!;
    expect(system.querySelector('mat-icon')?.textContent?.trim()).toBe('contrast');
  });

  it('switches to Dark', () => {
    open();

    items().find((candidate) => label(candidate) === 'Dark')!.click();

    expect(root.style.colorScheme).toBe('dark');
  });

  it('switches to Green', () => {
    open();

    items().find((candidate) => label(candidate) === 'Green')!.click();

    expect(root.dataset['palette']).toBe('green');
  });

  it('names the groups for screen readers', () => {
    open();

    expect(Array.from(document.querySelectorAll('[role="group"]')).map((group) => group.getAttribute('aria-label'))).toEqual(['Mode', 'Color']);
  });
});
