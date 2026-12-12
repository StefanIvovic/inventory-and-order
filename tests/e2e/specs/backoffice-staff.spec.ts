import { Page, expect, test } from '@playwright/test';

const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';

async function signIn(page: Page, email: string, password: string): Promise<void> {
  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('mat-toolbar')).toContainText(email);
}

async function signOut(page: Page): Promise<void> {
  await page.getByRole('button', { name: 'User menu' }).click();
  await page.getByRole('menuitem', { name: 'Sign out' }).click();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
}

async function openUsers(page: Page, search: string): Promise<void> {
  await page.getByRole('link', { name: 'Users', exact: true }).click();
  await expect(page).toHaveURL(/\/backoffice\/users$/);
  await page.getByRole('searchbox', { name: 'Search email' }).fill(search);
  await page.getByRole('searchbox', { name: 'Search email' }).press('Enter');
  await expect(page.locator('tr[mat-row]')).toHaveCount(1);
}

test('an administrator adds a staff user, gives a role on Access, and disables them', async ({ page }) => {
  expect(adminEmail, 'DEMO_ADMIN_EMAIL must be set').not.toBe('');
  const clerkEmail = `clerk-${Date.now()}@demo.test`;
  const clerkPassword = 'Clerk#Pass1';

  await signIn(page, adminEmail, adminPassword);
  await page.getByRole('link', { name: 'Users', exact: true }).click();
  await page.getByRole('button', { name: 'Add staff user' }).click();
  const add = page.locator('mat-dialog-container');
  await expect(add.getByLabel('Email')).toBeFocused();
  await add.getByLabel('Email').fill(clerkEmail);
  await add.getByLabel('First password').fill(clerkPassword);
  await add.getByRole('button', { name: 'Add', exact: true }).click();
  await expect(add).toHaveCount(0);
  await expect(page.locator('mat-snack-bar-container')).toContainText(`Staff user ${clerkEmail} added.`);

  await openUsers(page, clerkEmail);
  const row = page.locator('tr[mat-row]');
  await expect(row).toContainText('No roles');
  await expect(row).toContainText('Active');
  await expect(row.getByRole('button', { name: 'Roles' })).toHaveCount(0);

  await page.getByRole('link', { name: 'Access', exact: true }).click();
  await expect(page.getByRole('tab', { selected: true })).toHaveText('Identity');
  await page.getByRole('searchbox', { name: 'Search email' }).fill(clerkEmail);
  await page.getByRole('searchbox', { name: 'Search email' }).press('Enter');
  const person = page.locator('tr[mat-row]');
  await expect(person).toHaveCount(1);
  await person.getByRole('button', { name: 'Roles' }).click();
  const roles = page.locator('mat-dialog-container');
  await expect(roles).toContainText(`Roles for ${clerkEmail}`);
  const identity = roles.locator('section[data-service="Identity"]');
  await identity.getByRole('switch', { name: 'Viewer', exact: true }).click();
  await expect(identity.getByRole('switch', { name: 'Viewer', exact: true })).toBeChecked();
  await expect(identity.getByRole('switch', { name: 'Viewer', exact: true })).toBeEnabled();
  await roles.getByRole('button', { name: 'Close' }).click();
  await expect(person).toContainText('Viewer');

  await signOut(page);
  await signIn(page, clerkEmail, clerkPassword);
  await expect(page.locator('mat-nav-list a .label')).toHaveText(['Home', 'Users', 'Access', 'Products', 'Warehouses', 'Stock', 'Currencies']);
  await openUsers(page, clerkEmail);
  await expect(page.getByRole('button', { name: 'Add staff user' })).toHaveCount(0);
  await expect(page.locator('tr[mat-row]').getByRole('button')).toHaveCount(0);
  await page.getByRole('link', { name: 'Access', exact: true }).click();
  await expect(page.getByText("You don't have access to assign roles.")).toBeVisible();

  await signOut(page);
  await signIn(page, adminEmail, adminPassword);
  await openUsers(page, clerkEmail);
  await page.locator('tr[mat-row]').getByRole('button', { name: 'Disable' }).click();
  const confirm = page.locator('mat-dialog-container');
  await expect(confirm).toContainText(`Disable ${clerkEmail}? They will lose access to the backoffice.`);
  await confirm.getByRole('button', { name: 'Disable' }).click();
  await expect(page.locator('mat-snack-bar-container')).toContainText(`${clerkEmail} disabled.`);
  await expect(page.locator('tr[mat-row]')).toContainText('Disabled');
  const status = page.getByRole('combobox', { name: 'Status' });
  await status.click();
  await expect(page.getByRole('option', { name: 'Active' })).toBeVisible();
  await status.fill('dis');
  await expect(page.getByRole('option', { name: 'Active' })).toBeVisible();
  await status.press('Enter');
  await expect(page.getByRole('option', { name: 'Active' })).toHaveCount(0);
  await page.getByRole('option', { name: 'Disabled', exact: true }).click();
  await expect(status).toHaveValue('Disabled');
  await expect(page.locator('tr[mat-row]')).toHaveCount(1);
  await expect(page.locator('tr[mat-row]')).toContainText(clerkEmail);

  await signOut(page);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await page.getByLabel('Email').fill(clerkEmail);
  await page.getByLabel('Password').fill(clerkPassword);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toBeVisible();
  await expect(page).toHaveURL(/\/account\/login/);
});
