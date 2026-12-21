import AxeBuilder from '@axe-core/playwright';
import { APIRequestContext, Browser, Page, expect, test } from '@playwright/test';

const platformEmail = process.env['PLATFORM_ADMIN_EMAIL'] ?? '';
const platformPassword = process.env['PLATFORM_ADMIN_PASSWORD'] ?? '';
const shopName = 'Window Shop';
const password = 'Window#Pass1';
const productName = 'Blue mug';
const modes = ['light', 'dark'] as const;
const palettes = ['azure', 'blue', 'cyan', 'green', 'violet', 'magenta', 'rose', 'orange'] as const;
const backoffice = { 'X-Bff-App': 'backoffice' };

type Mode = (typeof modes)[number];
type Palette = (typeof palettes)[number];

let slug = '';
let customerEmail = '';
let productId = '';

async function signInToBackoffice(page: Page, email: string, secret: string): Promise<void> {
  await page.goto('/backoffice/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/account\/login/);
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(secret);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('button', { name: 'User menu' })).toBeVisible();
}

async function createShop(browser: Browser): Promise<string> {
  const identifier = `window-${Date.now()}`;
  const page = await browser.newPage();
  await signInToBackoffice(page, platformEmail, platformPassword);
  await page.goto('/backoffice/tenants');
  await page.getByRole('button', { name: 'Create tenant' }).click();
  const dialog = page.locator('mat-dialog-container');
  await expect(dialog.getByLabel('Identifier')).toBeFocused();
  await dialog.getByLabel('Identifier').fill(identifier);
  await dialog.getByLabel('Name').fill(shopName);
  await dialog.getByLabel('First admin email').fill(`admin@${identifier}.test`);
  await dialog.getByLabel('First admin password').fill(password);
  await dialog.getByRole('button', { name: 'Create' }).click();
  await expect(dialog).toHaveCount(0);
  await page.close();
  return identifier;
}

async function stockProduct(browser: Browser): Promise<string> {
  const page = await browser.newPage();
  await signInToBackoffice(page, `admin@${slug}.test`, password);
  const admin: APIRequestContext = page.request;
  await expect
    .poll(async () => (await admin.get('/api/product/currencies', { headers: backoffice })).status(), { message: 'Product has seeded the shop', timeout: 30_000 })
    .toBe(200);
  await expect
    .poll(async () => (await admin.get('/api/inventory/warehouses', { headers: backoffice })).status(), { message: 'Inventory has made the admin a manager', timeout: 30_000 })
    .toBe(200);
  const created = await admin.post('/api/product/products', {
    headers: backoffice,
    data: { sku: 'MUG-BLUE', name: productName, description: 'Holds a lot.\nDishwasher safe.', price: 12.5, currency: 'EUR' },
  });
  expect(created.status()).toBe(201);
  const id = (await created.json()).id as string;
  const warehouse = await admin.post('/api/inventory/warehouses', { headers: backoffice, data: { code: 'MAIN', name: 'Main warehouse', address: '1 Dock Road' } });
  expect(warehouse.status()).toBe(201);
  const warehouseId = (await warehouse.json()).id as string;
  await expect
    .poll(
      async () =>
        (
          await admin.post('/api/inventory/stock/receipts', {
            headers: { ...backoffice, 'Idempotency-Key': crypto.randomUUID() },
            data: { productId: id, warehouseId, quantity: 5 },
          })
        ).status(),
      { message: 'Inventory has the product and takes the receipt', timeout: 30_000 },
    )
    .toBe(201);
  await page.close();
  return id;
}

async function register(browser: Browser): Promise<string> {
  const email = `shopper@${slug}.test`;
  const page = await browser.newPage();
  await page.goto(`/shop/${slug}/`);
  await page.locator('mat-toolbar').getByRole('button', { name: 'Sign in' }).click();
  await page.getByRole('link', { name: 'Create an account' }).click();
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByLabel('Confirm password').fill(password);
  await page.getByRole('button', { name: 'Create account' }).click();
  await expect(page.getByRole('button', { name: 'Account menu' })).toContainText(email);
  await expect(async () => {
    await page.goto(`/shop/${slug}/products`);
    await expect(page.locator('tr[mat-row]')).toHaveCount(1, { timeout: 1_000 });
  }).toPass({ timeout: 20_000 });
  await page.close();
  return email;
}

async function signInToShop(page: Page): Promise<void> {
  await page.goto(`/shop/${slug}/`);
  await page.locator('mat-toolbar').getByRole('button', { name: 'Sign in' }).click();
  await page.getByLabel('Email').fill(customerEmail);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('button', { name: 'Account menu' })).toContainText(customerEmail);
}

async function useTheme(page: Page, mode: Mode, palette: Palette): Promise<void> {
  await page.evaluate((choice) => window.localStorage.setItem('storefront.theme', JSON.stringify(choice)), { mode, palette });
}

async function open(page: Page, path: string, title: string): Promise<void> {
  await page.goto(`/shop/${slug}/${path}`);
  await expect(page.locator('app-page-header h1')).toHaveText(title);
  await expect(page.locator('mat-progress-bar')).toHaveCount(0);
  await page.evaluate(() => document.fonts.ready);
}

const pages: [string, string, () => string][] = [
  ['Home', '', () => 'Home'],
  ['Products', 'products', () => 'Products'],
  ['Product', `products/`, () => productName],
  ['Account', 'account', () => 'Your account'],
];

function pathOf(path: string): string {
  return path === 'products/' ? `products/${productId}` : path;
}

test.beforeAll(async ({ browser }) => {
  test.setTimeout(120_000);
  expect(platformEmail, 'PLATFORM_ADMIN_EMAIL must be set').not.toBe('');
  slug = await createShop(browser);
  productId = await stockProduct(browser);
  customerEmail = await register(browser);
});

test.beforeEach(async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
});

test('a visitor sees the frame, the outlined controls and only the shop’s own files', async ({ page, baseURL }) => {
  const host = new URL(baseURL ?? 'http://localhost:8080').host;
  const outside: string[] = [];
  page.on('request', (request) => {
    const url = new URL(request.url());
    if ((url.protocol === 'http:' || url.protocol === 'https:') && url.host !== host) {
      outside.push(request.url());
    }
  });
  await open(page, '', 'Home');

  await expect(page.locator('mat-toolbar .title')).toHaveText(slug);
  await expect(page.locator('app-breadcrumbs [aria-current="page"]')).toHaveText('Home');
  await expect(page.locator('app-footer')).toContainText(slug);
  await expect(page.locator('mat-card.welcome')).toContainText(`Welcome to ${slug}.`);
  expect(await page.evaluate(() => getComputedStyle(document.body).fontFamily)).toContain('Roboto');
  expect(await page.locator('app-theme-menu mat-icon').evaluate((icon) => getComputedStyle(icon).fontFamily)).toContain('Material Symbols Outlined');
  expect(outside).toEqual([]);
});

test('a customer sees the shop’s name, breadcrumbs, cards and outlined fields on every page', async ({ page }) => {
  await signInToShop(page);

  await open(page, '', 'Home');
  await expect(page.locator('mat-toolbar .title')).toHaveText(shopName);
  await expect(page.locator('app-footer')).toContainText(shopName);
  await expect(page.locator('.areas mat-card')).toHaveCount(2);

  await open(page, 'products', 'Products');
  await expect(page.locator('app-breadcrumbs li')).toHaveText(['Home', 'Products'].map((name) => new RegExp(name)));
  const field = page.locator('mat-card.filters-card mat-form-field');
  await expect(field).toHaveClass(/mat-form-field-appearance-outline/);
  await expect(page.locator('mat-card.list-card tr[mat-row]')).toHaveCount(1);
  await expect(page.locator('.paging .range')).toHaveText('1–1 of 1 products');

  await page.getByRole('link', { name: productName }).click();
  await expect(page.locator('app-page-header h1')).toHaveText(productName);
  await expect(page.locator('app-breadcrumbs [aria-current="page"]')).toHaveText(productName);
  await expect(page.locator('mat-card [data-field="price"]')).toHaveText('12.5 EUR');

  await open(page, 'account', 'Your account');
  await expect(page.locator('mat-card')).toContainText(`Shop: ${shopName}`);
});

test('every color reads clearly in light and dark mode', async ({ page }) => {
  test.setTimeout(300_000);
  await signInToShop(page);
  const problems: string[] = [];

  for (const mode of modes) {
    for (const palette of palettes) {
      await useTheme(page, mode, palette);
      for (const [name, path, title] of pages) {
        await open(page, pathOf(path), title());
        await expect(page.locator('html')).toHaveAttribute('data-palette', palette);
        const result = await new AxeBuilder({ page }).withRules(['color-contrast']).analyze();
        for (const violation of result.violations) {
          for (const node of violation.nodes) {
            problems.push(`${mode} ${palette} ${name}: ${node.target.join(' ')} ${node.any.map((check) => check.message).join(' ')}`);
          }
        }
      }
    }
  }

  expect(problems).toEqual([]);
});

test('the visitor’s Home reads clearly in every color', async ({ page }) => {
  test.setTimeout(120_000);
  await page.goto(`/shop/${slug}/`);
  const problems: string[] = [];

  for (const mode of modes) {
    for (const palette of palettes) {
      await useTheme(page, mode, palette);
      await open(page, '', 'Home');
      const result = await new AxeBuilder({ page }).withRules(['color-contrast']).analyze();
      for (const violation of result.violations) {
        for (const node of violation.nodes) {
          problems.push(`${mode} ${palette} visitor Home: ${node.target.join(' ')}`);
        }
      }
    }
  }

  expect(problems).toEqual([]);
});
