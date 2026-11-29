import { expect, test } from '@playwright/test';

const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';

test('the seeded demo admin can use the Product service and assign its roles', async ({ page }) => {
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');

  const anonymous = await page.request.get('/api/product/roles', { headers: { 'X-Bff-App': 'backoffice' } });
  expect(anonymous.status()).toBe(401);

  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(adminEmail);
  await page.getByLabel('Password').fill(adminPassword);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('mat-toolbar')).toContainText(adminEmail);

  await expect
    .poll(async () => (await page.request.get('/api/product/roles', { headers: { 'X-Bff-App': 'backoffice' } })).status(), {
      message: 'Product has granted the seeded admin its administrator role',
      timeout: 30_000,
    })
    .toBe(200);

  const body = await (await page.request.get('/api/product/roles', { headers: { 'X-Bff-App': 'backoffice' } })).json();
  expect(body.canAssign).toBe(true);
  expect(body.roles.map((role: { name: string }) => role.name)).toEqual(['product.administrator', 'product.viewer']);
});
