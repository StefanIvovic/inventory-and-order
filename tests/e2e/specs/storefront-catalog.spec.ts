import { APIRequestContext, Page, expect, test } from '@playwright/test';

const slug = process.env['DEMO_TENANT_SLUG'] ?? '';
const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';
const backoffice = { 'X-Bff-App': 'backoffice' };

async function signInToBackoffice(page: Page): Promise<APIRequestContext> {
  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(adminEmail);
  await page.getByLabel('Password').fill(adminPassword);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('mat-toolbar')).toContainText(adminEmail);
  await expect
    .poll(async () => (await page.request.get('/api/product/currencies', { headers: backoffice })).status(), {
      message: 'Product has seeded the demo tenant',
      timeout: 30_000,
    })
    .toBe(200);
  await expect
    .poll(async () => (await page.request.get('/api/inventory/warehouses', { headers: backoffice })).status(), {
      message: 'Inventory has made the demo admin a manager',
      timeout: 30_000,
    })
    .toBe(200);
  return page.request;
}

async function register(page: Page, email: string): Promise<void> {
  const password = 'Shopper#Pass1';
  await page.goto(`/shop/${slug}/`);
  await page.locator('mat-toolbar').getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByRole('link', { name: 'Create an account' }).click();
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByLabel('Confirm password').fill(password);
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByRole('button', { name: 'Account menu' })).toContainText(email);
}

async function stockChange(admin: APIRequestContext, kind: 'receipts' | 'adjustments', data: object): Promise<number> {
  const response = await admin.post(`/api/inventory/stock/${kind}`, {
    headers: { ...backoffice, 'Idempotency-Key': crypto.randomUUID() },
    data,
  });
  return response.status();
}

async function searchFor(page: Page, sku: string): Promise<void> {
  const search = page.getByRole('searchbox', { name: 'Search products' });
  await search.fill(sku);
  await search.press('Enter');
}

test('a customer sees a product only while it is in stock and active', async ({ browser, page }) => {
  expect(slug, 'DEMO_TENANT_SLUG must be set').not.toBe('');
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const stamp = Date.now();
  const sku = `E2E-SHOP-${stamp}`;
  const name = `Shop mug ${stamp}`;

  const staff = await browser.newContext();
  const admin = await signInToBackoffice(await staff.newPage());
  const created = await admin.post('/api/product/products', {
    headers: backoffice,
    data: { sku, name, description: 'Holds a lot.\nDishwasher safe.', price: 12.5, currency: 'USD' },
  });
  expect(created.status()).toBe(201);
  const id = (await created.json()).id as string;
  const warehouse = await admin.post('/api/inventory/warehouses', {
    headers: backoffice,
    data: { code: `E2E-${stamp}`, name: `Shop warehouse ${stamp}`, address: '1 Dock Road' },
  });
  expect(warehouse.status()).toBe(201);
  const warehouseId = (await warehouse.json()).id as string;

  await page.goto(`/shop/${slug}/products`);
  await expect(page.getByText('Sign in to see the products.')).toBeVisible();

  await register(page, `e2e-shop-${stamp}@mail.test`);
  await page.getByRole('link', { name: 'Products', exact: true }).click();
  await expect(page).toHaveURL(new RegExp(`/shop/${slug}/products$`));
  await searchFor(page, sku);
  await expect(page.getByText('No products match this search.')).toBeVisible();

  await expect
    .poll(() => stockChange(admin, 'receipts', { productId: id, warehouseId, quantity: 3 }), {
      message: 'Inventory has the product and takes the receipt',
      timeout: 30_000,
    })
    .toBe(201);
  const row = page.locator('tr[mat-row]');
  await expect(async () => {
    await searchFor(page, sku);
    await expect(row).toHaveCount(1, { timeout: 500 });
  }).toPass({ timeout: 5_000 });
  await expect(row).toContainText(sku);
  await expect(row).toContainText('12.5 USD');

  await row.getByRole('link', { name }).click();
  await expect(page).toHaveURL(new RegExp(`/shop/${slug}/products/${id}$`));
  await expect(page.getByRole('heading', { name })).toBeVisible();
  await expect(page.locator('main')).toContainText(`SKU: ${sku}`);
  await expect(page.locator('main')).toContainText('Dishwasher safe.');

  expect(await stockChange(admin, 'adjustments', { productId: id, warehouseId, quantity: -3, reason: 'count-correction' })).toBe(201);
  await expect(async () => {
    await page.reload();
    await expect(page.getByText("This product isn't available.")).toBeVisible({ timeout: 500 });
  }).toPass({ timeout: 5_000 });

  expect(await stockChange(admin, 'receipts', { productId: id, warehouseId, quantity: 1 })).toBe(201);
  await expect(async () => {
    await page.reload();
    await expect(page.getByRole('heading', { name })).toBeVisible({ timeout: 500 });
  }).toPass({ timeout: 5_000 });

  expect((await admin.post(`/api/product/products/${id}/archive`, { headers: backoffice })).status()).toBe(204);
  await page.reload();
  await expect(page.getByText("This product isn't available.")).toBeVisible();
  await page.getByRole('link', { name: 'Back to products' }).click();
  await searchFor(page, sku);
  await expect(page.getByText('No products match this search.')).toBeVisible();

  const customerOnStaffRoute = await page.request.get('/api/product/products', { headers: { 'X-Bff-App': 'storefront' } });
  expect(customerOnStaffRoute.status()).toBe(403);
  await staff.close();
});
