import { expect, test } from '@playwright/test';

const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';
const headers = { 'X-Bff-App': 'backoffice' };

test('the demo admin has EUR and USD and can create and find a product', async ({ page }) => {
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');

  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(adminEmail);
  await page.getByLabel('Password').fill(adminPassword);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('mat-toolbar')).toContainText(adminEmail);

  await expect
    .poll(async () => (await page.request.get('/api/product/currencies', { headers })).status(), {
      message: 'Product has seeded the demo tenant',
      timeout: 30_000,
    })
    .toBe(200);

  const currencies = await (await page.request.get('/api/product/currencies', { headers })).json();
  expect(currencies.items.map((c: { code: string; isDefault: boolean }) => `${c.code}${c.isDefault ? '*' : ''}`)).toEqual(['EUR*', 'USD']);

  const sku = `E2E-${Date.now()}`;
  const created = await page.request.post('/api/product/products', {
    headers,
    data: { sku, name: 'End-to-end product', price: 9.99 },
  });
  expect(created.status()).toBe(201);

  const found = await (await page.request.get(`/api/product/products?q=${encodeURIComponent(sku)}`, { headers })).json();
  expect(found.items.map((p: { sku: string; currency: string }) => `${p.sku}|${p.currency}`)).toEqual([`${sku}|EUR`]);
});
