import { NgTemplateOutlet } from '@angular/common';
import { Component, booleanAttribute, computed, contentChild, contentChildren, effect, input, linkedSignal, model, signal, untracked } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { Observable, of, tap } from 'rxjs';
import { problemOf } from '../problems';
import { DataActions, DataColumn, DataFilters } from './column';
import { DataPage, DataRequest, DataSource, defaultPageSize, pageSizes } from './data-source';
import { KeysetPager, rangeText } from './keyset-pager';

export type TableState = 'loading' | 'no-access' | 'error' | 'empty' | 'loaded';

const invalidCursor = 'invalid-cursor';

@Component({
  selector: 'app-data-table',
  imports: [
    NgTemplateOutlet,
    MatTableModule,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatProgressBarModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
  ],
  template: `
    <ng-template #filtersContent>
      <div class="filters">
        @if (searchLabel(); as label) {
          <mat-form-field [class.search]="wideSearch()">
            <mat-label>{{ label }}</mat-label>
            <input
              matInput
              type="search"
              data-filter="q"
              [attr.maxlength]="searchMaxLength()"
              [value]="searchText()"
              (input)="type($event)"
              (keydown.enter)="applySearch()"
            />
            <button matIconButton matSuffix type="button" [attr.aria-label]="searchButtonLabel() ?? label" (click)="applySearch()">
              <mat-icon>search</mat-icon>
            </button>
          </mat-form-field>
        }
        <ng-content select="[appFilters]" />
      </div>
    </ng-template>

    <ng-template #listContent>
      @switch (state()) {
        @case ('loading') {
          <div class="state">
            <mat-progress-bar mode="indeterminate" [attr.aria-label]="loadingText()" />
          </div>
        }
        @case ('no-access') {
          <div class="state"><p>{{ noAccessText() }}</p></div>
        }
        @case ('error') {
          <div class="state">
            <p>{{ errorText() }}</p>
            <button matButton="outlined" type="button" (click)="retry()"><mat-icon>refresh</mat-icon>Try again</button>
          </div>
        }
        @default {
          @if (state() === 'empty') {
            <div class="state">
              @if (!filtered() && noneText(); as none) {
                <p>{{ none }}</p>
              } @else {
                <p>{{ emptyMessage() }}</p>
              }
              @if (hasFilters() && (filtered() || !noneText())) {
                <button matButton="outlined" type="button" (click)="clearFilters()"><mat-icon>filter_alt_off</mat-icon>Clear filters</button>
              }
            </div>
          } @else {
            <table mat-table [dataSource]="rows()">
              @for (column of columns(); track column) {
                <ng-container [matColumnDef]="column.key()">
                  <th mat-header-cell *matHeaderCellDef>{{ column.header() }}</th>
                  <td mat-cell *matCellDef="let row"><ng-container *ngTemplateOutlet="column.template; context: { $implicit: row }" /></td>
                </ng-container>
              }
              @if (actions(); as actionsColumn) {
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef>Actions</th>
                  <td mat-cell *matCellDef="let row"><ng-container *ngTemplateOutlet="actionsColumn.template; context: { $implicit: row }" /></td>
                </ng-container>
              }
              <tr mat-header-row *matHeaderRowDef="columnKeys()"></tr>
              <tr mat-row *matRowDef="let row; columns: columnKeys()"></tr>
            </table>
          }
          <div class="paging">
            <mat-form-field class="size">
              <mat-label>Rows per page</mat-label>
              <mat-select data-filter="size" [value]="size()" (selectionChange)="resize($event.value)">
                @for (option of sizes; track option) {
                  <mat-option [value]="option">{{ option }}</mat-option>
                }
              </mat-select>
            </mat-form-field>
            <span class="range">{{ range() }}</span>
            <button matButton type="button" [disabled]="index() === 0 || fetching()" (click)="previous()">
              <mat-icon>chevron_left</mat-icon>Previous
            </button>
            <button matButton type="button" [disabled]="!nextCursor() || fetching()" (click)="next()">
              Next<mat-icon iconPositionEnd>chevron_right</mat-icon>
            </button>
          </div>
        }
      }
    </ng-template>

    @if (appearance() === 'dialog') {
      @if (showFilters()) {
        <ng-container *ngTemplateOutlet="filtersContent" />
      }
      <div class="list">
        <ng-container *ngTemplateOutlet="listContent" />
      </div>
    } @else {
      @if (showFilters()) {
        <mat-card appearance="outlined" class="filters-card">
          <ng-container *ngTemplateOutlet="filtersContent" />
        </mat-card>
      }
      <mat-card appearance="outlined" class="list-card">
        <ng-container *ngTemplateOutlet="listContent" />
      </mat-card>
    }
  `,
  styles: `
    :host {
      display: contents;
    }
    .list table {
      width: 100%;
    }
    .search {
      width: 20rem;
      max-width: 100%;
    }
  `,
})
export class DataTable<TFilters extends object, TItem, TPage extends DataPage<TItem> = DataPage<TItem>> {
  readonly source = input.required<DataSource<TFilters, TItem, TPage>>();
  readonly noun = input.required<string>();
  readonly searchLabel = input<string | null>(null);
  readonly filters = model<TFilters>({} as TFilters);
  readonly defaults = input<TFilters>({} as TFilters);
  readonly search = model('');
  readonly prepare = input<Observable<unknown> | null>(null);
  readonly appearance = input<'page' | 'dialog'>('page');
  readonly emptyText = input<string>();
  readonly noneText = input<string | null>(null);
  readonly searchMaxLength = input<number | null>(null);
  readonly searchButtonLabel = input<string | null>(null);
  readonly wideSearch = input(false, { transform: booleanAttribute });
  readonly loadingLabel = input<string>();
  readonly noAccessMessage = input<string>();
  readonly errorMessage = input<string>();
  readonly rangeNoun = input<string>();

  protected readonly sizes = pageSizes;
  protected readonly size = signal(defaultPageSize);
  protected readonly columns = contentChildren(DataColumn);
  protected readonly actions = contentChild(DataActions);
  private readonly projectedFilters = contentChild(DataFilters);

  private readonly version = signal(0);
  private readonly scope = computed(() => ({ q: this.search(), filters: this.filters(), size: this.size(), version: this.version() }));
  private readonly pager = new KeysetPager<TItem, TPage>(this.scope);

  protected readonly index = this.pager.index;
  protected readonly searchText = linkedSignal(() => this.search());

  private readonly prepared = rxResource({
    params: () => ({ ready: this.prepare() }),
    stream: ({ params }) => params.ready ?? of(true),
  });

  private readonly request = computed<DataRequest<TFilters>>(() => {
    const scope = this.scope();
    const after = this.pager.after();
    return { q: scope.q, filters: scope.filters, size: scope.size, after, includeTotal: after === null };
  });

  private readonly page = rxResource({
    params: () => this.request(),
    stream: ({ params }) => {
      const cached = this.pager.cached(params.after);
      if (cached) {
        return of(cached);
      }

      return this.source()
        .load(params, { background: false })
        .pipe(tap((page) => this.pager.store(params.after, page)));
    },
  });

  private readonly shown = linkedSignal<TPage | undefined, TPage | undefined>({
    source: () => (this.page.hasValue() ? this.page.value() : undefined),
    computation: (value, previous) => value ?? previous?.value,
  });

  private readonly total = linkedSignal<unknown, number | null>({ source: this.scope, computation: () => null });

  readonly current = computed(() => this.shown());

  readonly state = computed<TableState>(() => {
    const failure = this.prepared.error() ?? this.page.error();
    if (failure) {
      const problem = problemOf(failure);
      if (problem?.code === invalidCursor) {
        return 'loading';
      }

      return problem?.status === 403 ? 'no-access' : 'error';
    }

    const shown = this.shown();
    if (!shown || !this.prepared.hasValue()) {
      return 'loading';
    }

    return shown.items.length === 0 ? 'empty' : 'loaded';
  });

  protected readonly rows = computed(() => this.shown()?.items ?? []);
  protected readonly nextCursor = computed(() => this.shown()?.nextCursor ?? null);
  protected readonly fetching = computed(() => this.page.isLoading());
  protected readonly columnKeys = computed(() => [...this.columns().map((column) => column.key()), ...(this.actions() ? ['actions'] : [])]);
  protected readonly filtered = computed(() => this.search() !== '' || JSON.stringify(this.filters()) !== JSON.stringify(this.defaults()));
  protected readonly hasFilters = computed(() => this.searchLabel() !== null || this.projectedFilters() !== undefined);
  protected readonly showFilters = computed(() => this.hasFilters() && (this.state() === 'loaded' || this.state() === 'empty'));
  protected readonly loadingText = computed(() => this.loadingLabel() ?? `Loading ${this.noun()}`);
  protected readonly noAccessText = computed(() => this.noAccessMessage() ?? `You don't have access to ${this.noun()}.`);
  protected readonly errorText = computed(() => this.errorMessage() ?? `${capitalized(this.noun())} could not be loaded.`);
  protected readonly emptyMessage = computed(() => this.emptyText() ?? `No ${this.noun()} match these filters.`);
  protected readonly range = computed(() =>
    rangeText(this.index(), this.size(), this.rows().length, this.total(), this.rangeNoun() ?? this.noun()),
  );

  constructor() {
    effect(() => {
      const failure = this.page.error();
      if (failure && problemOf(failure)?.code === invalidCursor) {
        untracked(() => this.restart());
      }
    });

    effect(() => {
      const page = this.page.hasValue() ? this.page.value() : undefined;
      if (!page) {
        return;
      }

      untracked(() => {
        if (typeof page.total === 'number') {
          this.total.set(page.total);
        }

        this.prefetch(page.nextCursor ?? null);
      });
    });
  }

  restart(): void {
    this.pager.forget();
    this.version.update((version) => version + 1);
  }

  reload(): void {
    this.pager.forget();
    this.page.reload();
  }

  protected retry(): void {
    if (this.prepared.error()) {
      this.prepared.reload();
    }

    if (this.page.error()) {
      this.reload();
    }
  }

  protected type(event: Event): void {
    this.searchText.set((event.target as HTMLInputElement).value);
  }

  protected applySearch(): void {
    this.search.set(this.searchText().trim());
    this.searchText.set(this.search());
    this.version.update((version) => version + 1);
  }

  protected clearFilters(): void {
    this.search.set('');
    this.searchText.set('');
    this.filters.set(this.defaults());
    this.version.update((version) => version + 1);
  }

  protected resize(size: number): void {
    this.size.set(size);
  }

  protected next(): void {
    const next = this.nextCursor();
    if (next) {
      this.pager.forward(next);
    }
  }

  protected previous(): void {
    this.pager.back();
  }

  private prefetch(after: string | null): void {
    if (!after || this.pager.cached(after)) {
      return;
    }

    const scope = this.scope();
    const request = { ...this.request(), after, includeTotal: false };
    this.source()
      .load(request, { background: true })
      .subscribe({
        next: (page) => {
          if (scope === this.scope()) {
            this.pager.store(after, page);
          }
        },
        error: () => undefined,
      });
  }
}

function capitalized(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1);
}
