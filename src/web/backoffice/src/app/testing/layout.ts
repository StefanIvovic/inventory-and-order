import { textOf } from './text';

export interface PageLayout {
  title: string;
  mainAction: HTMLButtonElement | null;
  filters: HTMLElement | null;
  list: HTMLElement | null;
}

export function layoutOf(element: HTMLElement): PageLayout {
  return {
    title: textOf(element.querySelector('app-page-header h1')),
    mainAction: element.querySelector<HTMLButtonElement>('app-page-header .actions button'),
    filters: element.querySelector<HTMLElement>('mat-card.filters-card'),
    list: element.querySelector<HTMLElement>('mat-card.list-card'),
  };
}

export function iconOf(element: Element | null | undefined): string | undefined {
  return element?.querySelector('mat-icon')?.textContent?.trim();
}

export function isFilled(button: Element | null | undefined): boolean {
  return button?.getAttribute('matbutton') === 'filled';
}
