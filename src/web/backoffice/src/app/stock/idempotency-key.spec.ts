import { IdempotencyKeys } from './idempotency-key';

describe('IdempotencyKeys', () => {
  it('keeps the key while the body stays the same and takes a new one when it changes', () => {
    let next = 0;
    const keys = new IdempotencyKeys(() => `key-${++next}`);

    expect(keys.keyFor({ quantity: 1 })).toBe('key-1');
    expect(keys.keyFor({ quantity: 1 })).toBe('key-1');
    expect(keys.keyFor({ quantity: 2 })).toBe('key-2');
    expect(keys.keyFor({ quantity: 1 })).toBe('key-3');
  });

  it('makes random UUIDs by default', () => {
    expect(new IdempotencyKeys().keyFor({})).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
  });
});
