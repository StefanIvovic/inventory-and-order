import { HttpErrorResponse } from '@angular/common/http';
import { Component, signal, viewChild } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, Subject, defer, of, throwError } from 'rxjs';
import { textOf } from '../testing/text';
import { DataActions, DataColumn, DataFilters } from './column';
import { DataPage, DataRequest, DataSource, LoadOptions } from './data-source';
import { DataTable } from './data-table';

interface Person {
  email: string;
  createdAt: string;
}

interface Filters {
  role: string | null;
}

interface Call {
  request: DataRequest<Filters>;
  options: LoadOptions;
  reply: Subject<DataPage<Person>>;
}

class FakeSource implements DataSource<Filters, Person> {
  readonly calls: Call[] = [];

  load(request: DataRequest<Filters>, options: LoadOptions): Observable<DataPage<Person>> {
    const reply = new Subject<DataPage<Person>>();
    this.calls.push({ request, options, reply });
    return reply;
  }

  get last(): Call {
    return this.calls[this.calls.length - 1];
  }

  foreground(): Call[] {
    return this.calls.filter((call) => !call.options.background);
  }
}

const noFilters: Filters = { role: null };

@Component({
  imports: [DataTable, DataColumn, DataActions, DataFilters],
  template: `
    <app-data-table
      [source]="source"
      noun="people"
      [searchLabel]="searchLabel"
      [(filters)]="filters"
      [defaults]="defaults"
      [(search)]="search"
      [prepare]="prepare"
      [appearance]="appearance"
      [noneText]="noneText"
      [searchMaxLength]="searchMaxLength"
      [wideSearch]="wideSearch"
      [searchButtonLabel]="searchButtonLabel"
    >
      @if (withFilters) {
        <div appFilters><button type="button" class="viewers" (click)="filters.set({ role: 'viewer' })">Viewers</button></div>
      }
      <ng-template appColumn="email" header="Email" let-person>{{ person.email }}</ng-template>
      <ng-template appColumn="createdAt" header="Created" let-person>{{ person.createdAt }}</ng-template>
      <ng-template appActions let-person><button type="button" class="act">Act on {{ person.email }}</button></ng-template>
    </app-data-table>
  `,
})
class Host {
  source = new FakeSource();
  searchLabel: string | null = 'Search email';
  withFilters = true;
  filters = signal<Filters>(noFilters);
  defaults = noFilters;
  search = signal('');
  prepare: Observable<unknown> | null = null;
  appearance: 'page' | 'dialog' = 'page';
  noneText: string | null = null;
  searchMaxLength: number | null = null;
  wideSearch = false;
  searchButtonLabel: string | null = null;
  readonly table = viewChild.required(DataTable);
}

function people(count: number, from = 1): Person[] {
  return Array.from({ length: count }, (_, i) => ({ email: `p${from + i}@x.test`, createdAt: 'today' }));
}

function problem(status: number, code: string): HttpErrorResponse {
  return new HttpErrorResponse({ status, error: { code } });
}

describe('DataTable', () => {
  let fixture: ComponentFixture<Host>;
  let host: Host;
  let element: HTMLElement;

  function create(change: (host: Host) => void = () => undefined): void {
    fixture = TestBed.createComponent(Host);
    host = fixture.componentInstance;
    change(host);
    element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
  }

  async function settle(): Promise<void> {
    for (let turn = 0; turn < 3; turn++) {
      TestBed.tick();
      await new Promise((resolve) => setTimeout(resolve));
    }

    fixture.detectChanges();
  }

  async function reply(call: Call, page: DataPage<Person>): Promise<void> {
    call.reply.next(page);
    call.reply.complete();
    await settle();
  }

  async function fail(call: Call, error: unknown): Promise<void> {
    call.reply.error(error);
    await settle();
  }

  async function start(page: DataPage<Person> = { items: people(25), nextCursor: 'c1', total: 30 }): Promise<void> {
    create();
    await settle();
    await reply(host.source.calls[0], page);
  }

  const button = (text: string) => Array.from(element.querySelectorAll<HTMLButtonElement>('button')).find((candidate) => textOf(candidate) === text);
  const rows = () => Array.from(element.querySelectorAll('tr[mat-row]')).map((row) => Array.from(row.querySelectorAll('td')).map((cell) => textOf(cell)));
  const headers = () => Array.from(element.querySelectorAll('th')).map((cell) => textOf(cell));
  const range = () => element.querySelector('.range')?.textContent?.trim();
  const searchBox = () => element.querySelector<HTMLInputElement>('input[data-filter="q"]')!;

  async function click(text: string): Promise<void> {
    button(text)!.click();
    await settle();
  }

  async function type(text: string): Promise<void> {
    searchBox().value = text;
    searchBox().dispatchEvent(new Event('input'));
    await settle();
  }

  async function pickSize(size: number): Promise<void> {
    element.querySelector<HTMLElement>('mat-select[data-filter="size"] .mat-mdc-select-trigger')!.click();
    await settle();
    Array.from(document.querySelectorAll<HTMLElement>('mat-option'))
      .find((option) => option.textContent?.trim() === String(size))!
      .click();
    await settle();
  }

  describe('paging', () => {
    it('loads the first 25 rows with the total and shows the range', async () => {
      await start();

      expect(host.source.calls[0].request).toEqual({ q: '', filters: noFilters, size: 25, after: null, includeTotal: true });
      expect(host.source.calls[0].options).toEqual({ background: false });
      expect(rows()).toHaveLength(25);
      expect(range()).toBe('1–25 of 30 people');
    });

    it('moves to the next page and back without asking again', async () => {
      await start();
      const prefetch = host.source.last;
      expect(prefetch.request).toMatchObject({ after: 'c1', includeTotal: false });
      expect(prefetch.options).toEqual({ background: true });
      await reply(prefetch, { items: people(5, 26), nextCursor: null });

      await click('Next');
      expect(host.source.foreground()).toHaveLength(1);
      expect(rows()[0][0]).toBe('p26@x.test');
      expect(range()).toBe('26–30 of 30 people');
      expect(button('Previous')!.disabled).toBe(false);
      expect(button('Next')!.disabled).toBe(true);

      await click('Previous');
      expect(host.source.foreground()).toHaveLength(1);
      expect(rows()[0][0]).toBe('p1@x.test');
      expect(button('Previous')!.disabled).toBe(true);
    });

    it('fetches the next page itself when the background fetch has not arrived', async () => {
      await start();

      await click('Next');

      const next = host.source.foreground()[1];
      expect(next.request).toEqual({ q: '', filters: noFilters, size: 25, after: 'c1', includeTotal: false });
      expect(button('Next')!.disabled).toBe(true);
      expect(button('Previous')!.disabled).toBe(true);
      await reply(next, { items: people(5, 26), nextCursor: null });
      expect(rows()[0][0]).toBe('p26@x.test');
      expect(range()).toBe('26–30 of 30 people');
    });

    it('starts again on page 1 with the total when the page size changes', async () => {
      await start();
      await click('Next');

      await pickSize(10);

      expect(host.source.foreground().at(-1)!.request).toEqual({ q: '', filters: noFilters, size: 10, after: null, includeTotal: true });
    });

    it('starts again from page 1 without an error when the cursor is no longer valid', async () => {
      await start();
      await click('Next');

      await fail(host.source.foreground()[1], problem(422, 'invalid-cursor'));

      const restart = host.source.foreground().at(-1)!;
      expect(restart.request).toMatchObject({ after: null, includeTotal: true });
      expect(element.textContent).not.toContain('could not be loaded');
      await reply(restart, { items: people(3), nextCursor: null, total: 3 });
      expect(range()).toBe('1–3 of 3 people');
    });

    it('shows only the answer to the newest request', async () => {
      await start();
      await click('Next');
      const older = host.source.foreground()[1];

      host.filters.set({ role: 'viewer' });
      await settle();
      const newer = host.source.foreground().at(-1)!;
      expect(newer.request).toMatchObject({ filters: { role: 'viewer' }, after: null });

      await reply(older, { items: [{ email: 'stale@x.test', createdAt: 'x' }], nextCursor: null });
      await reply(newer, { items: [{ email: 'viewer@x.test', createdAt: 'x' }], nextCursor: null, total: 1 });
      expect(rows().map((row) => row[0])).toEqual(['viewer@x.test']);
    });
  });

  describe('search and filters', () => {
    it('sends nothing while typing and searches the trimmed text on Enter', async () => {
      await start();
      const before = host.source.foreground().length;

      await type('  ann ');
      expect(host.source.foreground()).toHaveLength(before);

      searchBox().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await settle();
      expect(host.source.foreground().at(-1)!.request).toEqual({ q: 'ann', filters: noFilters, size: 25, after: null, includeTotal: true });
      expect(host.search()).toBe('ann');
    });

    it('searches with the search button', async () => {
      await start();
      await type('bob');

      element.querySelector<HTMLButtonElement>('button[aria-label="Search email"]')!.click();
      await settle();

      expect(host.source.foreground().at(-1)!.request.q).toBe('bob');
    });

    it('starts again from page 1 when a filter changes', async () => {
      await start();
      await click('Next');

      element.querySelector<HTMLButtonElement>('button.viewers')!.click();
      await settle();

      expect(host.source.foreground().at(-1)!.request).toEqual({ q: '', filters: { role: 'viewer' }, size: 25, after: null, includeTotal: true });
    });

    it('says when nothing matches and clears the search and filters', async () => {
      await start();
      await type('zz');
      searchBox().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
      await settle();
      await reply(host.source.foreground().at(-1)!, { items: [], nextCursor: null, total: 0 });

      expect(element.textContent).toContain('No people match these filters.');

      await click('Clear filters');

      expect(host.search()).toBe('');
      expect(host.filters()).toEqual(noFilters);
      expect(host.source.foreground().at(-1)!.request).toEqual({ q: '', filters: noFilters, size: 25, after: null, includeTotal: true });
      await reply(host.source.foreground().at(-1)!, { items: people(2), nextCursor: null, total: 2 });
      expect(searchBox().value).toBe('');
    });
  });

  describe('states', () => {
    it('shows a labeled progress bar while the first page loads', async () => {
      create();
      await settle();

      expect(element.querySelector('mat-progress-bar')?.getAttribute('aria-label')).toBe('Loading people');
      expect(element.querySelector('.filters-card')).toBeNull();
    });

    it('says when the user has no access', async () => {
      create();
      await settle();

      await fail(host.source.calls[0], problem(403, 'permission-denied'));

      expect(element.textContent).toContain("You don't have access to people.");
      expect(element.querySelector('table')).toBeNull();
    });

    it('shows an error with Try again, which loads again', async () => {
      create();
      await settle();
      await fail(host.source.calls[0], problem(500, 'boom'));

      expect(element.textContent).toContain('People could not be loaded.');
      await click('Try again');

      expect(host.source.foreground()).toHaveLength(2);
      await reply(host.source.foreground()[1], { items: people(1), nextCursor: null, total: 1 });
      expect(rows()).toHaveLength(1);
    });

    it('loads the preparation together with the first page and shows the page only when both arrived', async () => {
      const ready = new Subject<boolean>();
      create((h) => (h.prepare = ready));
      await settle();

      expect(host.source.calls).toHaveLength(1);
      await reply(host.source.calls[0], { items: people(1), nextCursor: null, total: 1 });
      expect(rows()).toHaveLength(0);
      expect(element.querySelector('mat-progress-bar')).not.toBeNull();

      ready.next(true);
      ready.complete();
      await settle();
      expect(rows()).toHaveLength(1);
    });

    it('fails when the preparation fails and Try again retries both', async () => {
      let attempts = 0;
      create((h) => (h.prepare = defer(() => (++attempts === 1 ? throwError(() => problem(500, 'boom')) : of(true)))));
      await settle();
      await fail(host.source.calls[0], problem(500, 'boom'));

      expect(element.textContent).toContain('People could not be loaded.');

      await click('Try again');

      expect(attempts).toBe(2);
      expect(host.source.foreground()).toHaveLength(2);
      await reply(host.source.foreground()[1], { items: people(1), nextCursor: null, total: 1 });
      expect(rows()).toHaveLength(1);
    });

    it('offers the whole page from the source, with its own fields', async () => {
      await start({ items: people(1), nextCursor: null, total: 1, canCreate: true } as DataPage<Person>);

      expect(host.table().current()).toMatchObject({ canCreate: true });
    });
  });

  describe('columns and actions', () => {
    it('shows the columns in order with the actions last', async () => {
      await start({ items: people(1), nextCursor: null, total: 1 });

      expect(headers()).toEqual(['Email', 'Created', 'Actions']);
      expect(rows()).toEqual([['p1@x.test', 'today', 'Act on p1@x.test']]);
      expect(element.querySelector('td.mat-column-createdAt')).not.toBeNull();
    });

    it('starts again from page 1 on restart and loads the current page again on reload', async () => {
      await start();
      await click('Next');
      await reply(host.source.foreground()[1], { items: people(5, 26), nextCursor: null });

      host.table().reload();
      await settle();
      expect(host.source.foreground().at(-1)!.request).toMatchObject({ after: 'c1' });

      host.table().restart();
      await settle();
      expect(host.source.foreground().at(-1)!.request).toMatchObject({ after: null, includeTotal: true });
    });

    it('keeps the 033 layout classes and filter hooks', async () => {
      await start();

      expect(element.querySelector('mat-card.filters-card .filters input[data-filter="q"]')).not.toBeNull();
      expect(element.querySelector('mat-card.list-card table')).not.toBeNull();
      expect(element.querySelector('mat-card.list-card .paging mat-select[data-filter="size"]')).not.toBeNull();
    });

    it('says the list has nothing yet, without Clear filters, when nothing is filtered', async () => {
      create((h) => (h.noneText = 'No people yet.'));
      await settle();
      await reply(host.source.calls[0], { items: [], nextCursor: null, total: 0 });

      expect(element.textContent).toContain('No people yet.');
      expect(button('Clear filters')).toBeUndefined();

      element.querySelector<HTMLButtonElement>('button.viewers')!.click();
      await settle();
      await reply(host.source.foreground().at(-1)!, { items: [], nextCursor: null, total: 0 });
      expect(element.textContent).toContain('No people match these filters.');
      expect(button('Clear filters')).toBeDefined();
    });

    it('limits the search length and widens the search box when asked', async () => {
      create((h) => {
        h.searchMaxLength = 200;
        h.wideSearch = true;
        h.searchButtonLabel = 'Search people';
      });
      await settle();
      await reply(host.source.calls[0], { items: people(1), nextCursor: null, total: 1 });

      expect(searchBox().maxLength).toBe(200);
      expect(element.querySelector('mat-form-field.search input[data-filter="q"]')).not.toBeNull();
      expect(element.querySelector('button[aria-label="Search people"]')).not.toBeNull();
    });

    it('shows no filters card without a search box or filters', async () => {
      create((h) => {
        h.searchLabel = null;
        h.withFilters = false;
      });
      await settle();
      await reply(host.source.calls[0], { items: [], nextCursor: null, total: 0 });

      expect(element.querySelector('.filters-card')).toBeNull();
      expect(button('Clear filters')).toBeUndefined();
    });

    it('drops the cards inside a dialog', async () => {
      create((h) => (h.appearance = 'dialog'));
      await settle();
      await reply(host.source.calls[0], { items: people(1), nextCursor: null, total: 1 });

      expect(element.querySelector('mat-card')).toBeNull();
      expect(element.querySelector('.filters input[data-filter="q"]')).not.toBeNull();
      expect(rows()).toHaveLength(1);
    });
  });
});
