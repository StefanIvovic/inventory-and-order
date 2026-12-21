import { APIRequestContext, Locator, Page, expect, test } from '@playwright/test';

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

async function openAccess(page: Page): Promise<void> {
  await page.getByRole('link', { name: 'Access', exact: true }).click();
  await expect(page).toHaveURL(/\/backoffice\/access(\?service=[a-z]+)?$/);
}

async function findOnTab(page: Page, email: string): Promise<Locator> {
  const row = page.locator('tr[mat-row]', { hasText: email });
  await expect(async () => {
    const search = page.getByRole('searchbox', { name: 'Search email' });
    await search.fill(email);
    await search.press('Enter');
    await expect(row).toHaveCount(1, { timeout: 1_000 });
  }).toPass({ timeout: 15_000 });
  return row;
}

async function section(dialog: Locator, label: string): Promise<Locator> {
  const part = dialog.locator(`section[data-service="${label}"]`);
  await expect(async () => {
    const retry = part.getByRole('button', { name: 'Try again' });
    if (await retry.isVisible()) {
      await retry.click();
    }

    await expect(part.getByRole('switch').first()).toBeVisible({ timeout: 1_000 });
  }).toPass({ timeout: 15_000 });
  return part;
}

async function turnOn(part: Locator, role: string): Promise<void> {
  const toggle = part.getByRole('switch', { name: role, exact: true });
  await toggle.click();
  await expect(toggle).toBeChecked();
  await expect(toggle).toBeEnabled();
}

test("an administrator gives a new staff user Product's Viewer and Inventory's Operator in one dialog", async ({ browser, page }) => {
  test.setTimeout(60_000);
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const stamp = Date.now();
  const sku = `E2E-AC-${stamp}`;
  const warehouse = `AC-${stamp}`;
  const clerkEmail = `access-${stamp}@demo.test`;
  const clerkPassword = 'Access#Pass1';

  await signIn(page, adminEmail, adminPassword);
  const admin = page.request;
  await waitUntilAllowed(admin, '/api/product/currencies', 'Product has seeded the demo tenant');
  await waitUntilAllowed(admin, '/api/inventory/warehouses', 'Inventory has made the demo admin a manager');
  await waitUntilAllowed(admin, '/api/order/roles', 'Order has made the demo admin a manager');
  await create(admin, '/api/product/products', { sku, name: `Access mug ${stamp}`, price: 5, currency: 'EUR' });
  await create(admin, '/api/inventory/warehouses', { code: warehouse, name: `Access depot ${stamp}`, address: '1 Dock Road' });

  await page.getByRole('link', { name: 'Users', exact: true }).click();
  await page.getByRole('button', { name: 'Add staff user' }).click();
  const add = page.locator('mat-dialog-container');
  await add.getByLabel('Email').fill(clerkEmail);
  await add.getByLabel('First password').fill(clerkPassword);
  await add.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(add).toHaveCount(0);

  await openAccess(page);
  await expect(page.getByRole('tab')).toHaveText(['Identity', 'Product', 'Inventory', 'Order']);
  const row = await findOnTab(page, clerkEmail);
  await expect(row).toContainText('No roles');
  await row.getByRole('button', { name: 'Roles' }).click();
  const dialog = page.locator('mat-dialog-container');
  await expect(dialog).toContainText(`Roles for ${clerkEmail}`);
  await expect(dialog.locator('section h3')).toHaveText(['Identity', 'Product', 'Inventory', 'Order']);
  await turnOn(await section(dialog, 'Product'), 'Viewer');
  await turnOn(await section(dialog, 'Inventory'), 'Operator');
  await dialog.getByRole('button', { name: 'Close' }).click();
  await expect(dialog).toHaveCount(0);

  const breadcrumb = page.getByRole('navigation', { name: 'Breadcrumb' });
  await page.getByRole('tab', { name: 'Inventory' }).click();
  await expect(page).toHaveURL(/\/backoffice\/access\?service=inventory$/);
  await expect(breadcrumb).toHaveText(/Home.*Access.*Inventory/);
  await page.reload();
  await expect(page.getByRole('tab', { selected: true })).toHaveText('Inventory');
  await expect(breadcrumb).toHaveText(/Home.*Access.*Inventory/);

  const session = await browser.newContext();
  const clerk = await session.newPage();
  await signIn(clerk, clerkEmail, clerkPassword);
  await clerk.getByRole('link', { name: 'Products', exact: true }).click();
  await expect(clerk).toHaveURL(/\/backoffice\/products$/);
  await expect(clerk.getByRole('button', { name: 'Create product' })).toHaveCount(0);
  await expect(clerk.locator('h1')).toHaveText('Products');

  await clerk.getByRole('link', { name: 'Stock', exact: true }).click();
  await clerk.getByRole('button', { name: 'Receive stock' }).click();
  const receive = clerk.locator('mat-dialog-container');
  await expect(async () => {
    const find = clerk.getByRole('searchbox', { name: 'Find a product by SKU or name' });
    await find.fill(sku);
    await find.press('Enter');
    await expect(receive.getByRole('combobox', { name: 'Product' })).toContainText(sku, { timeout: 500 });
  }).toPass({ timeout: 5_000 });
  await receive.getByRole('combobox', { name: 'Warehouse' }).click();
  await clerk.getByRole('option', { name: new RegExp(`^${warehouse} `) }).click();
  await receive.getByLabel('Quantity').fill('2');
  await receive.getByRole('button', { name: 'Receive', exact: true }).click();
  await expect(receive).toHaveCount(0);
  await expect(clerk.locator('mat-snack-bar-container', { hasText: `Received 2 of ${sku} in ${warehouse}.` })).toBeVisible();

  await openAccess(clerk);
  await expect(clerk.getByText("You don't have access to assign roles.")).toBeVisible();
  await session.close();
});

test("a user with only Inventory's Manager role sees only Inventory and gives a colleague Operator", async ({ browser, page }) => {
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const stamp = Date.now();
  const managerEmail = `inv-manager-${stamp}@demo.test`;
  const colleagueEmail = `inv-colleague-${stamp}@demo.test`;
  const password = 'Manager#Pass1';

  await signIn(page, adminEmail, adminPassword);
  const admin = page.request;
  await waitUntilAllowed(admin, '/api/inventory/warehouses', 'Inventory has made the demo admin a manager');
  const managerId = await create(admin, '/api/identity/users', { email: managerEmail, password });
  await create(admin, '/api/identity/users', { email: colleagueEmail, password });
  await expect
    .poll(async () => (await admin.put(`/api/inventory/users/${managerId}/roles/inventory.manager`, { headers: backoffice })).status(), {
      message: 'Inventory knows the new staff user',
      timeout: 10_000,
    })
    .toBe(204);

  const session = await browser.newContext();
  const manager = await session.newPage();
  await signIn(manager, managerEmail, password);
  expect((await manager.request.get('/api/identity/staff', { headers: backoffice })).status()).toBe(403);
  expect((await manager.request.get('/api/product/staff', { headers: backoffice })).status()).toBe(403);

  await openAccess(manager);
  await expect(manager.getByRole('tab')).toHaveText(['Inventory']);
  const otherCalls: string[] = [];
  manager.on('request', (request) => {
    const path = new URL(request.url()).pathname;
    if (path.startsWith('/api/identity/') || path.startsWith('/api/product/')) {
      otherCalls.push(path);
    }
  });

  const row = await findOnTab(manager, colleagueEmail);
  await row.getByRole('button', { name: 'Roles' }).click();
  const dialog = manager.locator('mat-dialog-container');
  await expect(dialog.locator('section h3')).toHaveText(['Inventory']);
  await turnOn(await section(dialog, 'Inventory'), 'Operator');
  await dialog.getByRole('button', { name: 'Close' }).click();
  await expect(row).toContainText('Operator');
  expect(otherCalls).toEqual([]);
  await session.close();
});
