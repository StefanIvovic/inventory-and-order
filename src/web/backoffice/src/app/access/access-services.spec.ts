import { accessServices } from './access-services';

describe('access services', () => {
  it('lists every service that owns roles, Order last', () => {
    expect(accessServices).toEqual([
      { label: 'Identity', url: '/api/identity' },
      { label: 'Product', url: '/api/product' },
      { label: 'Inventory', url: '/api/inventory' },
      { label: 'Order', url: '/api/order' },
    ]);
  });
});
