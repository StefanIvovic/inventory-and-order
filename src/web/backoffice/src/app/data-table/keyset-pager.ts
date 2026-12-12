import { Signal, WritableSignal, computed, linkedSignal } from '@angular/core';
import { DataPage } from './data-source';

export class KeysetPager<TItem> {
  readonly index: WritableSignal<number>;
  readonly after: Signal<string | null>;

  private readonly cursors: WritableSignal<(string | null)[]>;
  private readonly cache = new Map<string, DataPage<TItem>>();
  private cachedScope: string | null = null;

  constructor(private readonly scope: () => unknown) {
    this.index = linkedSignal({ source: scope, computation: () => 0 });
    this.cursors = linkedSignal<unknown, (string | null)[]>({ source: scope, computation: () => [null] });
    this.after = computed(() => this.cursors()[this.index()] ?? null);
  }

  forward(next: string): void {
    const index = this.index();
    this.cursors.update((cursors) => [...cursors.slice(0, index + 1), next]);
    this.index.set(index + 1);
  }

  back(): void {
    this.index.update((index) => Math.max(0, index - 1));
  }

  cached(after: string | null): DataPage<TItem> | undefined {
    return this.pages().get(after ?? '');
  }

  store(after: string | null, page: DataPage<TItem>): void {
    this.pages().set(after ?? '', page);
  }

  forget(): void {
    this.cache.clear();
  }

  private pages(): Map<string, DataPage<TItem>> {
    const scope = JSON.stringify(this.scope());
    if (scope !== this.cachedScope) {
      this.cache.clear();
      this.cachedScope = scope;
    }

    return this.cache;
  }
}

export function rangeText(index: number, size: number, count: number, total: number | null, noun: string): string {
  if (count === 0) {
    return '';
  }

  const from = index * size + 1;
  const to = from + count - 1;
  return total === null ? `${from}–${to}` : `${from}–${to} of ${total.toLocaleString('en-US')} ${noun}`;
}
