import { Page, expect, test } from '@playwright/test';

const adminEmail = process.env['DEMO_ADMIN_EMAIL'] ?? '';
const adminPassword = process.env['DEMO_ADMIN_PASSWORD'] ?? '';

async function signIn(page: Page): Promise<void> {
  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(adminEmail);
  await page.getByLabel('Password').fill(adminPassword);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.locator('mat-toolbar')).toContainText(adminEmail);
}

async function choose(page: Page, name: string): Promise<void> {
  await page.getByRole('button', { name: 'Theme' }).click();
  await page.getByRole('menuitemradio', { name }).click();
}

test('a theme chosen in the menu is applied before the page starts and kept after signing in again', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'light' });
  await signIn(page);

  await choose(page, 'Dark');
  await choose(page, 'Green');

  const root = page.locator('html');
  await expect(root).toHaveAttribute('data-palette', 'green');
  await expect(root).toHaveCSS('color-scheme', 'dark');

  const firstPaint: string[] = [];
  await page.exposeFunction('reportTheme', (value: string) => firstPaint.push(value));
  await page.addInitScript(() => {
    document.addEventListener('DOMContentLoaded', () => {
      const element = document.documentElement;
      void (window as unknown as { reportTheme(value: string): void }).reportTheme(`${element.style.colorScheme}/${element.dataset['palette']}`);
    });
  });
  await page.reload();
  await expect(page.locator('mat-toolbar')).toContainText(adminEmail);
  expect(firstPaint).toEqual(['dark/green']);

  const background = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  const [red, green, blue] = background.match(/\d+/g)!.map(Number);
  expect(red + green + blue).toBeLessThan(150);

  await page.getByRole('button', { name: 'User menu' }).click();
  await page.getByRole('menuitem', { name: 'Sign out' }).click();
  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
  await expect(root).toHaveCSS('color-scheme', 'dark');
  await signIn(page);
  await expect(root).toHaveCSS('color-scheme', 'dark');
  await expect(root).toHaveAttribute('data-palette', 'green');
});

test('System follows the computer and nothing chosen means System and azure', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.goto('/backoffice/');

  const root = page.locator('html');
  await expect(root).toHaveAttribute('data-palette', 'azure');
  await expect(root).toHaveCSS('color-scheme', 'light dark');
  const dark = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);

  await page.emulateMedia({ colorScheme: 'light' });
  await expect.poll(() => page.evaluate(() => getComputedStyle(document.body).backgroundColor)).not.toBe(dark);
});
