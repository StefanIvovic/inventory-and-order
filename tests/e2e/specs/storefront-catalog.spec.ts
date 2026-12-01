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
  return page.request;
}

async function register(page: Page, email: string): Promise<void> {
  const password = 'Shopper#Pass1';
  await page.goto(`/shop/${slug}/`);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByRole('link', { name: 'Create an account' }).click();
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByLabel('Confirm password').fill(password);
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByRole('button', { name: 'Account menu' })).toContainText(email);
}

test('a customer finds a product made in the backoffice, opens it, and loses it when it is archived', async ({ browser, page }) => {
  expect(slug, 'DEMO_TENANT_SLUG must be set').not.toBe('');
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const sku = `E2E-SHOP-${Date.now()}`;
  const name = `Shop mug ${Date.now()}`;

  const staff = await browser.newContext();
  const admin = await signInToBackoffice(await staff.newPage());
  const created = await admin.post('/api/product/products', {
    headers: backoffice,
    data: { sku, name, description: 'Holds a lot.\nDishwasher safe.', price: 12.5, currency: 'USD' },
  });
  expect(created.status()).toBe(201);
  const id = (await created.json()).id as string;

  await page.goto(`/shop/${slug}/products`);
  await expect(page.getByText('Sign in to see the products.')).toBeVisible();

  await register(page, `e2e-shop-${Date.now()}@mail.test`);
  await page.getByRole('link', { name: 'Products', exact: true }).click();
  await expect(page).toHaveURL(new RegExp(`/shop/${slug}/products$`));
  const search = page.getByRole('searchbox', { name: 'Search products' });
  await search.fill(sku);
  await search.press('Enter');
  const row = page.locator('tr[mat-row]');
  await expect(row).toHaveCount(1);
  await expect(row).toContainText(sku);
  await expect(row).toContainText('12.5 USD');

  await row.getByRole('link', { name }).click();
  await expect(page).toHaveURL(new RegExp(`/shop/${slug}/products/${id}$`));
  await expect(page.getByRole('heading', { name })).toBeVisible();
  await expect(page.locator('main')).toContainText(`SKU: ${sku}`);
  await expect(page.locator('main')).toContainText('Dishwasher safe.');

  expect((await admin.post(`/api/product/products/${id}/archive`, { headers: backoffice })).status()).toBe(204);
  await page.reload();
  await expect(page.getByText("This product isn't available.")).toBeVisible();
  await page.getByRole('link', { name: 'Back to products' }).click();
  await search.fill(sku);
  await search.press('Enter');
  await expect(page.getByText('No products match this search.')).toBeVisible();

  const customerOnStaffRoute = await page.request.get('/api/product/products', { headers: { 'X-Bff-App': 'storefront' } });
  expect(customerOnStaffRoute.status()).toBe(403);
  await staff.close();
});
