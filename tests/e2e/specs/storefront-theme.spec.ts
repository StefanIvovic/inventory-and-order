import { Page, expect, test } from '@playwright/test';

const slug = process.env['DEMO_TENANT_SLUG'] ?? '';

async function choose(page: Page, name: string): Promise<void> {
  await page.getByRole('button', { name: 'Theme' }).click();
  await page.getByRole('menuitemradio', { name }).click();
}

test('a theme chosen in the storefront is applied before the page starts and kept apart from the backoffice', async ({ page }) => {
  expect(slug, 'DEMO_TENANT_SLUG must be set').not.toBe('');
  await page.emulateMedia({ colorScheme: 'light' });
  await page.goto(`/shop/${slug}/`);
  await expect(page.locator('mat-toolbar').getByRole('button', { name: 'Sign in' })).toBeVisible();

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
  await expect(page.locator('mat-toolbar').getByRole('button', { name: 'Sign in' })).toBeVisible();
  expect(firstPaint).toEqual(['dark/green']);

  const background = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  const [red, green, blue] = background.match(/\d+/g)!.map(Number);
  expect(red + green + blue).toBeLessThan(150);

  await page.goto('/backoffice/');
  await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
  await expect(root).toHaveAttribute('data-palette', 'azure');
  await expect(root).toHaveCSS('color-scheme', 'light dark');
});

test('the storefront follows the computer and nothing chosen means System and azure', async ({ page }) => {
  await page.emulateMedia({ colorScheme: 'dark' });
  await page.goto(`/shop/${slug}/`);

  const root = page.locator('html');
  await expect(root).toHaveAttribute('data-palette', 'azure');
  await expect(root).toHaveCSS('color-scheme', 'light dark');
  const dark = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);

  await page.emulateMedia({ colorScheme: 'light' });
  await expect.poll(() => page.evaluate(() => getComputedStyle(document.body).backgroundColor)).not.toBe(dark);
});
