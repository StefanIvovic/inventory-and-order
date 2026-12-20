import { Page, expect, test } from '@playwright/test';

const slug = process.env['DEMO_TENANT_SLUG'] ?? '';
const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';
const backoffice = { 'X-Bff-App': 'backoffice' };

async function signInToBackoffice(page: Page): Promise<void> {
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
}

async function registerCustomer(page: Page, email: string): Promise<void> {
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
  await page.getByRole('link', { name: 'Products', exact: true }).click();
}

async function createWarehouse(page: Page, code: string, name: string): Promise<void> {
  await page.getByRole('button', { name: 'Create warehouse' }).click();
  const dialog = page.locator('mat-dialog-container');
  await expect(dialog.getByLabel('Code')).toBeFocused();
  await dialog.getByLabel('Code').fill(code);
  await dialog.getByLabel('Name').fill(name);
  await dialog.getByLabel('Address').fill('1 Dock Road');
  await dialog.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(dialog).toHaveCount(0);
  await expect(page.locator('mat-snack-bar-container', { hasText: `Warehouse ${code} saved.` })).toBeVisible();
}

async function searchFor(page: Page, label: string, text: string): Promise<void> {
  const search = page.getByRole('searchbox', { name: label });
  await search.fill(text);
  await search.press('Enter');
}

async function deactivate(page: Page, code: string): Promise<void> {
  await searchFor(page, 'Search code or name', code);
  const row = page.locator('tr[mat-row]', { hasText: code });
  await expect(row).toHaveCount(1);
  await row.getByRole('button', { name: 'Deactivate' }).click();
  await page.locator('mat-dialog-container').getByRole('button', { name: 'Deactivate' }).click();
}

test('a manager adds warehouses and a product with stock, adjusts it away, and customers follow the stock', async ({ browser, page }) => {
  expect(slug, 'DEMO_TENANT_SLUG must be set').not.toBe('');
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const stamp = Date.now();
  const main = `MAIN-${stamp}`;
  const north = `NORTH-${stamp}`;
  const sku = `E2E-INV-${stamp}`;
  const name = `Stocked mug ${stamp}`;

  await signInToBackoffice(page);
  await page.getByRole('link', { name: 'Warehouses', exact: true }).click();
  await expect(page).toHaveURL(/\/backoffice\/warehouses$/);
  await createWarehouse(page, main, `Main ${stamp}`);
  await createWarehouse(page, north, `North ${stamp}`);

  await page.getByRole('link', { name: 'Products', exact: true }).click();
  await page.getByRole('button', { name: 'Create product' }).click();
  const create = page.locator('mat-dialog-container');
  await expect(create).toContainText('First stock (optional)');
  await expect(create.getByLabel('SKU')).toBeFocused();
  await create.getByLabel('SKU').fill(sku);
  await create.getByLabel('Name').fill(name);
  await create.getByLabel('Price').fill('8');
  await create.getByLabel('Quantity').fill('5');
  await create.getByRole('combobox', { name: 'Warehouse' }).click();
  await page.getByRole('option', { name: new RegExp(`^${main} `) }).click();
  await create.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(create).toHaveCount(0, { timeout: 10_000 });
  await expect(page.locator('mat-snack-bar-container', { hasText: `Product ${sku} saved with 5 in ${main}.` })).toBeVisible();

  await page.getByRole('link', { name: 'Stock', exact: true }).click();
  await expect(page).toHaveURL(/\/backoffice\/stock$/);
  await searchFor(page, 'Search SKU or product name', sku);
  const stockRow = page.locator('tr[mat-row]');
  await expect(stockRow).toHaveCount(1);
  await expect(stockRow).toContainText(main);
  await expect(stockRow.locator('td').nth(3)).toHaveText('5');
  await stockRow.getByRole('button', { name: 'History' }).click();
  const history = page.locator('mat-dialog-container');
  await expect(history).toContainText(`History of ${sku} in ${main}`);
  const entries = history.locator('tr[mat-row]');
  await expect(entries).toHaveCount(1);
  await expect(entries).toContainText('Received');
  await expect(entries).toContainText('+5');
  await history.getByRole('button', { name: 'Close' }).click();
  await expect(history).toHaveCount(0);

  const shopper = await browser.newContext();
  const shop = await shopper.newPage();
  await registerCustomer(shop, `e2e-inventory-${stamp}@mail.test`);
  const listed = shop.locator('tr[mat-row]', { hasText: sku });
  await expect(async () => {
    await searchFor(shop, 'Search products', sku);
    await expect(listed).toHaveCount(1, { timeout: 500 });
  }).toPass({ timeout: 5_000 });

  await stockRow.getByRole('button', { name: 'Adjust' }).click();
  const adjust = page.locator('mat-dialog-container');
  await expect(adjust.locator(':focus')).toHaveCount(1);
  await adjust.getByLabel('Change').fill('-5');
  await expect(adjust).toContainText('On hand after: 0');
  await adjust.getByRole('combobox', { name: 'Reason' }).click();
  await page.getByRole('option', { name: 'Damaged', exact: true }).click();
  await adjust.getByRole('button', { name: 'Adjust', exact: true }).click();
  await expect(adjust).toHaveCount(0);
  await expect(page.locator('mat-snack-bar-container', { hasText: `Adjusted ${sku} in ${main} by -5. On hand there: 0.` })).toBeVisible();
  await expect(stockRow.locator('td').nth(3)).toHaveText('0');
  await expect(async () => {
    await searchFor(shop, 'Search products', sku);
    await expect(shop.getByText('No products match this search.')).toBeVisible({ timeout: 500 });
  }).toPass({ timeout: 5_000 });

  await page.getByRole('button', { name: 'Receive stock' }).click();
  const receive = page.locator('mat-dialog-container');
  await expect(receive.locator(':focus')).toHaveCount(1);
  await searchFor(page, 'Find a product by SKU or name', sku);
  await expect(receive.getByRole('combobox', { name: 'Product' })).toContainText(sku);
  await receive.getByRole('combobox', { name: 'Warehouse' }).click();
  await page.getByRole('option', { name: new RegExp(`^${main} `) }).click();
  await receive.getByLabel('Quantity').fill('1');
  await receive.getByRole('button', { name: 'Receive', exact: true }).click();
  await expect(receive).toHaveCount(0);
  await expect(page.locator('mat-snack-bar-container', { hasText: `Received 1 of ${sku} in ${main}. On hand there: 1.` })).toBeVisible();

  await page.getByRole('link', { name: 'Warehouses', exact: true }).click();
  await deactivate(page, main);
  await expect(page.locator('mat-snack-bar-container', { hasText: 'A warehouse that holds stock cannot be deactivated.' })).toBeVisible();
  await expect(page.locator('tr[mat-row]', { hasText: main })).toContainText('Active');

  await deactivate(page, north);
  await expect(page.locator('mat-snack-bar-container', { hasText: `Warehouse ${north} deactivated.` })).toBeVisible();
  await expect(page.getByText('No warehouses match these filters.')).toBeVisible();
  await shopper.close();
});
