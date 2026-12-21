import AxeBuilder from '@axe-core/playwright';
import { Browser, Locator, Page, expect, test } from '@playwright/test';

const platformEmail = process.env['PLATFORM_ADMIN_EMAIL'] ?? '';
const platformPassword = process.env['PLATFORM_ADMIN_PASSWORD'] ?? '';
const shopName = 'Look Shop';
const password = 'Look#Pass1';
const modes = ['light', 'dark'] as const;
const palettes = ['azure', 'blue', 'cyan', 'green', 'violet', 'magenta', 'rose', 'orange'] as const;

type Mode = (typeof modes)[number];
type Palette = (typeof palettes)[number];

let adminEmail = '';

async function signIn(page: Page, email: string, secret: string): Promise<void> {
  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(secret);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('button', { name: 'User menu' })).toBeVisible();
}

async function createShop(browser: Browser): Promise<string> {
  const slug = `look-${Date.now()}`;
  const email = `admin@${slug}.test`;
  const page = await browser.newPage();
  await signIn(page, platformEmail, platformPassword);
  await page.goto('/backoffice/tenants');
  await page.getByRole('button', { name: 'Create tenant' }).click();
  const dialog = page.locator('mat-dialog-container');
  await expect(dialog.getByLabel('Identifier')).toBeFocused();
  await dialog.getByLabel('Identifier').fill(slug);
  await dialog.getByLabel('Name').fill(shopName);
  await dialog.getByLabel('First admin email').fill(email);
  await dialog.getByLabel('First admin password').fill(password);
  await dialog.getByRole('button', { name: 'Create' }).click();
  await expect(dialog).toHaveCount(0);
  await page.close();
  return email;
}

async function useTheme(page: Page, mode: Mode, palette: Palette): Promise<void> {
  await page.addInitScript((choice) => window.localStorage.setItem('backoffice.theme', JSON.stringify(choice)), { mode, palette });
}

async function open(page: Page, path: string): Promise<void> {
  await page.goto(`/backoffice/${path}`);
  await expect(page.locator('app-page-header h1')).toBeVisible();
  await settled(page);
}

async function settled(page: Page): Promise<void> {
  await expect(page.locator('mat-progress-bar')).toHaveCount(0);
  await page.evaluate(() => document.fonts.ready);
  await page.waitForFunction(() => document.getAnimations().every((animation) => animation.playState !== 'running'));
}

async function openRoles(page: Page): Promise<Locator> {
  await open(page, 'access');
  await expect(page.locator('tr[mat-row]')).toHaveCount(1);
  await page.getByRole('button', { name: 'Roles' }).click();
  const dialog = page.locator('mat-dialog-container');
  await expect(dialog.locator('mat-slide-toggle').first()).toBeVisible();
  await settled(page);
  return dialog;
}

function varying(page: Page): Locator[] {
  return [
    page.locator('[aria-label="User menu"]'),
    page.locator('td.mat-column-email'),
    page.locator('td.mat-column-createdAt'),
  ];
}

async function pinTimes(page: Page): Promise<void> {
  await page.locator('td.mat-column-createdAt').evaluateAll((cells) => cells.forEach((cell) => (cell.textContent = 'Jun 15, 2026, 10:00:00 AM')));
}

async function looksLike(page: Page, name: string): Promise<void> {
  await pinTimes(page);
  await expect(page).toHaveScreenshot(name, { mask: varying(page), animations: 'disabled', caret: 'hide' });
}

async function dialogLooksLike(dialog: Locator, name: string): Promise<void> {
  await expect(dialog).toHaveScreenshot(name, { mask: [dialog.locator('[mat-dialog-title]')], animations: 'disabled', caret: 'hide' });
}

test.beforeAll(async ({ browser }) => {
  expect(platformEmail, 'PLATFORM_ADMIN_EMAIL must be set').not.toBe('');
  adminEmail = await createShop(browser);
});

test.beforeEach(async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  await page.clock.setFixedTime(new Date('2026-06-15T10:00:00Z'));
});

for (const mode of modes) {
  test(`key pages look as designed in ${mode} mode`, async ({ page }) => {
    await useTheme(page, mode, 'azure');
    await page.goto('/backoffice/');
    await expect(page.getByRole('button', { name: 'Sign in' })).toBeVisible();
    await page.evaluate(() => document.fonts.ready);
    await looksLike(page, `sign-in-${mode}.png`);

    await signIn(page, adminEmail, password);
    await expect(page.locator('mat-toolbar .title')).toHaveText(`Backoffice – ${shopName}`);
    await open(page, '');
    await looksLike(page, `home-${mode}.png`);

    await open(page, 'users');
    await expect(page.locator('tr[mat-row]')).toHaveCount(1);
    await looksLike(page, `users-${mode}.png`);

    await page.getByRole('button', { name: 'Add staff user' }).click();
    await expect(page.locator('mat-dialog-container').getByLabel('Email')).toBeFocused();
    await dialogLooksLike(page.locator('mat-dialog-container'), `add-staff-${mode}.png`);
    await page.keyboard.press('Escape');
    await expect(page.locator('mat-dialog-container')).toHaveCount(0);

    await dialogLooksLike(await openRoles(page), `access-roles-${mode}.png`);
    await page.keyboard.press('Escape');

    await open(page, 'products');
    await looksLike(page, `products-${mode}.png`);

    await open(page, 'stock');
    await looksLike(page, `stock-${mode}.png`);
  });
}

test('every color reads clearly in light and dark mode', async ({ page }) => {
  test.setTimeout(300_000);
  await signIn(page, adminEmail, password);
  const problems: string[] = [];

  for (const mode of modes) {
    for (const palette of palettes) {
      await page.evaluate((choice) => window.localStorage.setItem('backoffice.theme', JSON.stringify(choice)), { mode, palette });

      const views: [string, () => Promise<unknown>][] = [
        ['Home', () => open(page, '')],
        ['Users', () => open(page, 'users')],
        ['Access roles', () => openRoles(page)],
      ];
      for (const [name, show] of views) {
        await show();
        const result = await new AxeBuilder({ page }).withRules(['color-contrast']).analyze();
        for (const violation of result.violations) {
          for (const node of violation.nodes) {
            problems.push(`${mode} ${palette} ${name}: ${node.target.join(' ')} ${node.any.map((check) => check.message).join(' ')}`);
          }
        }
      }
      await page.keyboard.press('Escape');
    }
  }

  expect(problems).toEqual([]);
});
