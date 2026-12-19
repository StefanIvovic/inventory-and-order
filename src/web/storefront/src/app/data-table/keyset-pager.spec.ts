import { signal } from '@angular/core';
import { KeysetPager, rangeText } from './keyset-pager';

describe('KeysetPager', () => {
  it('starts on the first page with no cursor', () => {
    const pager = new KeysetPager<string>(signal('a'));

    expect(pager.index()).toBe(0);
    expect(pager.after()).toBeNull();
  });

  it('moves forward to the cursor it is given and back to the one before', () => {
    const pager = new KeysetPager<string>(signal('a'));

    pager.forward('c1');
    pager.forward('c2');
    expect(pager.index()).toBe(2);
    expect(pager.after()).toBe('c2');

    pager.back();
    expect(pager.index()).toBe(1);
    expect(pager.after()).toBe('c1');

    pager.back();
    pager.back();
    expect(pager.index()).toBe(0);
    expect(pager.after()).toBeNull();
  });

  it('replaces the later cursors when it moves forward from an earlier page', () => {
    const pager = new KeysetPager<string>(signal('a'));
    pager.forward('c1');
    pager.forward('c2');
    pager.back();

    pager.forward('other');

    expect(pager.after()).toBe('other');
  });

  it('starts over when the scope changes', () => {
    const scope = signal('a');
    const pager = new KeysetPager<string>(scope);
    pager.forward('c1');

    scope.set('b');

    expect(pager.index()).toBe(0);
    expect(pager.after()).toBeNull();
  });

  it('keeps pages for the current scope only', () => {
    const scope = signal('a');
    const pager = new KeysetPager<string>(scope);
    const page = { items: ['x'], nextCursor: 'c1' };
    pager.store(null, page);
    pager.store('c1', { items: ['y'] });

    expect(pager.cached(null)).toBe(page);
    expect(pager.cached('c1')?.items).toEqual(['y']);
    expect(pager.cached('c2')).toBeUndefined();

    scope.set('b');
    expect(pager.cached(null)).toBeUndefined();
  });

  it('forgets every page on request', () => {
    const pager = new KeysetPager<string>(signal('a'));
    pager.store(null, { items: ['x'] });

    pager.forget();

    expect(pager.cached(null)).toBeUndefined();
  });
});

describe('rangeText', () => {
  it('shows the rows on screen and the total with thousands separators', () => {
    expect(rangeText(0, 25, 25, 312, 'users')).toBe('1–25 of 312 users');
    expect(rangeText(2, 25, 25, 2_000_000, 'users')).toBe('51–75 of 2,000,000 users');
  });

  it('shows the real count on a short last page', () => {
    expect(rangeText(1, 25, 6, 31, 'users')).toBe('26–31 of 31 users');
  });

  it('leaves the total out when it is unknown', () => {
    expect(rangeText(0, 10, 10, null, 'users')).toBe('1–10');
  });

  it('is empty when there are no rows', () => {
    expect(rangeText(0, 25, 0, 0, 'users')).toBe('');
  });
});
