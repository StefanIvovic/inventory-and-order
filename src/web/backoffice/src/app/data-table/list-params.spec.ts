import { listParams } from './list-params';

describe('listParams', () => {
  function all(request: Parameters<typeof listParams>[0]): Record<string, string | null> {
    const params = listParams(request);
    return Object.fromEntries(params.keys().map((key) => [key, params.get(key)]));
  }

  it('sends the size and leaves out empty search, filters, cursor and total', () => {
    expect(all({ q: '  ', filters: { role: null, status: undefined, kind: '' }, size: 25, after: null, includeTotal: false })).toEqual({ size: '25' });
  });

  it('sends the trimmed search, the filters, the cursor and the total when set', () => {
    expect(all({ q: ' ann ', filters: { role: 'identity.viewer' }, size: 10, after: 'c1', includeTotal: true })).toEqual({
      size: '10',
      q: 'ann',
      role: 'identity.viewer',
      after: 'c1',
      includeTotal: 'true',
    });
  });
});
