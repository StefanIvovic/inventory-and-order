import { Page, expect, test } from '@playwright/test';

const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';
const headers = { 'X-Bff-App': 'backoffice' };

async function signIn(page: Page): Promise<void> {
  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(adminEmail);
  await page.getByLabel('Password').fill(adminPassword);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('mat-toolbar')).toContainText(adminEmail);
}

test('an administrator creates, finds, edits and archives a product, and sees the currencies', async ({ page }) => {
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const sku = `E2E-UI-${Date.now()}`;

  await signIn(page);
  await expect
    .poll(async () => (await page.request.get('/api/product/currencies', { headers })).status(), {
      message: 'Product has seeded the demo tenant',
      timeout: 30_000,
    })
    .toBe(200);

  await page.getByRole('link', { name: 'Products', exact: true }).click();
  await expect(page).toHaveURL(/\/backoffice\/products$/);
  await page.getByRole('button', { name: 'Create product' }).click();
  const create = page.locator('mat-dialog-container');
  await expect(create).toContainText('Create product');
  await expect(create.getByRole('combobox', { name: 'Currency' })).toContainText('EUR');
  await expect(create.getByLabel('SKU')).toBeFocused();
  await create.getByLabel('SKU').fill(sku);
  await create.getByLabel('Name').fill('End-to-end mug');
  await create.getByLabel('Price').fill('9.5');
  await create.getByRole('combobox', { name: 'Currency' }).click();
  await page.getByRole('option', { name: /^USD/ }).click();
  await create.getByRole('button', { name: 'Create', exact: true }).click();
  await expect(create).toHaveCount(0);
  await expect(page.locator('mat-snack-bar-container', { hasText: `Product ${sku} saved.` })).toBeVisible();

  const search = page.getByRole('searchbox', { name: 'Search SKU or name' });
  await search.fill(sku);
  await search.press('Enter');
  const row = page.locator('tr[mat-row]');
  await expect(row).toHaveCount(1);
  await expect(row).toContainText(sku);
  await expect(row).toContainText('9.5 USD');
  await expect(row).toContainText('Active');

  await row.getByRole('button', { name: 'Edit' }).click();
  const edit = page.locator('mat-dialog-container');
  await expect(edit.getByLabel('SKU')).toHaveValue(sku);
  await expect(edit.getByLabel('SKU')).toHaveAttribute('readonly', /.*/);
  await expect(edit.locator(':focus')).toHaveCount(1);
  await edit.getByLabel('Price').fill('12');
  await edit.getByRole('button', { name: 'Save', exact: true }).click();
  await expect(edit).toHaveCount(0);
  await expect(row).toContainText('12 USD');

  await row.getByRole('button', { name: 'Archive' }).click();
  const confirm = page.locator('mat-dialog-container');
  await expect(confirm).toContainText(`Archive ${sku}? You can restore it later.`);
  await confirm.getByRole('button', { name: 'Archive' }).click();
  await expect(page.locator('mat-snack-bar-container', { hasText: `Product ${sku} archived.` })).toBeVisible();
  await expect(page.getByText('No products match these filters.')).toBeVisible();

  await page.getByRole('combobox', { name: 'Status' }).click();
  await page.getByRole('option', { name: 'Archived', exact: true }).click();
  await expect(row).toHaveCount(1);
  await expect(row).toContainText(sku);
  await expect(row).toContainText('Archived');
  await expect(row.getByRole('button', { name: 'Restore' })).toBeVisible();

  await page.getByRole('link', { name: 'Currencies', exact: true }).click();
  await expect(page).toHaveURL(/\/backoffice\/currencies$/);
  const euro = page.locator('tr[mat-row]', { hasText: 'EUR' });
  await expect(euro).toContainText('Default');
  await expect(euro.getByRole('button', { name: 'Remove' })).toHaveCount(0);
});
