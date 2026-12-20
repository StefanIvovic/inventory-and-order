import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { textOf } from './text';

export interface TableView<T> {
  fixture: ComponentFixture<T>;
  element: HTMLElement;
  detect(): Promise<void>;
  button(text: string): HTMLButtonElement | undefined;
  rows(): string[][];
  range(): string | undefined;
  search(text: string): Promise<void>;
  choose(filter: string, option: string): Promise<void>;
  options(filter: string): Promise<(string | undefined)[]>;
}

export async function renderTable<T>(component: Type<T>, setup: (fixture: ComponentFixture<T>) => void = () => undefined): Promise<TableView<T>> {
  const fixture = TestBed.createComponent(component);
  setup(fixture);
  const element = fixture.nativeElement as HTMLElement;
  const detect = async () => {
    for (let turn = 0; turn < 3; turn++) {
      fixture.detectChanges();
      await new Promise((resolve) => setTimeout(resolve));
    }
  };
  const trigger = (filter: string) => element.querySelector<HTMLElement>(`mat-select[data-filter="${filter}"] .mat-mdc-select-trigger`);
  const view: TableView<T> = {
    fixture,
    element,
    detect,
    button: (text) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text),
    rows: () => Array.from(element.querySelectorAll('tr[mat-row]')).map((row) => Array.from(row.querySelectorAll('td')).map((cell) => textOf(cell))),
    range: () => element.querySelector('.range')?.textContent?.trim(),
    search: async (text) => {
      const input = element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;
      input.value = text;
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await detect();
    },
    choose: async (filter, option) => {
      trigger(filter)?.click();
      await detect();
      Array.from(document.querySelectorAll<HTMLElement>('mat-option')).find((candidate) => candidate.textContent?.trim() === option)?.click();
      await detect();
    },
    options: async (filter) => {
      trigger(filter)?.click();
      await detect();
      const texts = Array.from(document.querySelectorAll<HTMLElement>('mat-option')).map((option) => option.textContent?.trim());
      document.querySelector<HTMLElement>('.cdk-overlay-backdrop')?.click();
      await detect();
      return texts;
    },
  };
  await detect();
  return view;
}

export function paramsOf(request: { request: { params: { keys(): string[]; get(key: string): string | null } } }): Record<string, string | null> {
  const params = request.request.params;
  return Object.fromEntries(params.keys().map((key) => [key, params.get(key)]));
}
