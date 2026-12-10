import { APIRequestContext, Page, expect, test } from '@playwright/test';

const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';
const backoffice = { 'X-Bff-App': 'backoffice' };

async function signIn(page: Page, email: string, password: string): Promise<void> {
  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('mat-toolbar')).toContainText(email);
}

async function waitUntilAllowed(request: APIRequestContext, url: string, message: string): Promise<void> {
  await expect.poll(async () => (await request.get(url, { headers: backoffice })).status(), { message, timeout: 30_000 }).toBe(200);
}

async function create(admin: APIRequestContext, url: string, data: object): Promise<string> {
  const response = await admin.post(url, { headers: backoffice, data });
  expect(response.status(), await response.text()).toBe(201);
  return (await response.json()).id;
}

async function searchFor(page: Page, label: string, text: string): Promise<void> {
  const search = page.getByRole('searchbox', { name: label });
  await search.fill(text);
  await search.press('Enter');
}

test("a staff user with only Inventory's Operator role receives stock without asking Product", async ({ browser, page }) => {
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const stamp = Date.now();
  const sku = `E2E-OP-${stamp}`;
  const warehouse = `OP-${stamp}`;
  const operatorEmail = `operator-${stamp}@demo.test`;
  const operatorPassword = 'Operator#Pass1';

  await signIn(page, adminEmail, adminPassword);
  const admin = page.request;
  await waitUntilAllowed(admin, '/api/product/currencies', 'Product has seeded the demo tenant');
  await waitUntilAllowed(admin, '/api/inventory/warehouses', 'Inventory has made the demo admin a manager');
  await create(admin, '/api/product/products', { sku, name: `Operator mug ${stamp}`, price: 5, currency: 'EUR' });
  await create(admin, '/api/inventory/warehouses', { code: warehouse, name: `Operator depot ${stamp}`, address: '1 Dock Road' });
  const operatorId = await create(admin, '/api/identity/users', { email: operatorEmail, password: operatorPassword });
  await expect
    .poll(async () => (await admin.put(`/api/inventory/users/${operatorId}/roles/inventory.operator`, { headers: backoffice })).status(), {
      message: 'Inventory knows the new staff user',
      timeout: 10_000,
    })
    .toBe(204);

  const session = await browser.newContext();
  const operator = await session.newPage();
  await signIn(operator, operatorEmail, operatorPassword);
  expect((await operator.request.get('/api/product/products', { headers: backoffice })).status()).toBe(403);

  await operator.getByRole('link', { name: 'Stock', exact: true }).click();
  await expect(operator).toHaveURL(/\/backoffice\/stock$/);
  const productCalls: string[] = [];
  operator.on('request', (request) => {
    if (new URL(request.url()).pathname.startsWith('/api/product/')) {
      productCalls.push(request.url());
    }
  });

  await operator.getByRole('button', { name: 'Receive stock' }).click();
  const receive = operator.locator('mat-dialog-container');
  await expect(receive.locator(':focus')).toHaveCount(1);
  await expect(async () => {
    await searchFor(operator, 'Find a product by SKU or name', sku);
    await expect(receive.getByRole('combobox', { name: 'Product' })).toContainText(sku, { timeout: 500 });
  }).toPass({ timeout: 5_000 });
  await receive.getByRole('combobox', { name: 'Warehouse' }).click();
  await operator.getByRole('option', { name: new RegExp(`^${warehouse} `) }).click();
  await receive.getByLabel('Quantity').fill('3');
  await receive.getByRole('button', { name: 'Receive', exact: true }).click();
  await expect(receive).toHaveCount(0);
  await expect(operator.locator('mat-snack-bar-container', { hasText: `Received 3 of ${sku} in ${warehouse}. On hand there: 3.` })).toBeVisible();

  await searchFor(operator, 'Search SKU or product name', sku);
  const row = operator.locator('tr[mat-row]');
  await expect(row).toHaveCount(1);
  await expect(row).toContainText(warehouse);
  await expect(row.locator('td').nth(3)).toHaveText('3');
  expect(productCalls).toEqual([]);
  await session.close();
});
