import { TestBed } from '@angular/core/testing';
import { palettes } from './palettes';
import { THEME_STORAGE, ThemeService, ThemeStorage, themeKey } from './theme.service';

class MemoryStorage implements ThemeStorage {
  readonly values = new Map<string, string>();

  getItem(key: string): string | null {
    return this.values.get(key) ?? null;
  }

  setItem(key: string, value: string): void {
    this.values.set(key, value);
  }
}

class BlockedStorage implements ThemeStorage {
  getItem(): string | null {
    throw new DOMException('Blocked', 'SecurityError');
  }

  setItem(): void {
    throw new DOMException('Blocked', 'SecurityError');
  }
}

describe('ThemeService', () => {
  const root = document.documentElement;

  afterEach(() => {
    root.style.colorScheme = '';
    delete root.dataset['palette'];
  });

  it('keeps the choice under the storefront key, apart from the backoffice', () => {
    expect(themeKey).toBe('storefront.theme');
  });

  function start(storage: ThemeStorage | null): ThemeService {
    TestBed.configureTestingModule({ providers: [{ provide: THEME_STORAGE, useValue: storage }] });
    return TestBed.inject(ThemeService);
  }

  function stored(value: string): MemoryStorage {
    const storage = new MemoryStorage();
    storage.setItem(themeKey, value);
    return storage;
  }

  it('starts with System and azure when nothing was chosen in this browser', () => {
    const theme = start(new MemoryStorage());

    expect(theme.mode()).toBe('system');
    expect(theme.palette()).toBe('azure');
    expect(root.style.colorScheme).toBe('light dark');
    expect(root.dataset['palette']).toBe('azure');
  });

  it('applies the choice saved in this browser', () => {
    const theme = start(stored('{"mode":"dark","palette":"green"}'));

    expect(theme.mode()).toBe('dark');
    expect(theme.palette()).toBe('green');
    expect(root.style.colorScheme).toBe('dark');
    expect(root.dataset['palette']).toBe('green');
  });

  it.each([
    ['an unknown mode and color', '{"mode":"sepia","palette":"teal"}', 'system', 'azure'],
    ['an unknown color only', '{"mode":"light","palette":"teal"}', 'light', 'azure'],
    ['an unknown mode only', '{"mode":"sepia","palette":"rose"}', 'system', 'rose'],
    ['text that is not a choice', 'not json', 'system', 'azure'],
    ['a value of the wrong shape', '["dark","green"]', 'system', 'azure'],
  ])('falls back to the defaults for %s', (_, value, mode, palette) => {
    const theme = start(stored(value));

    expect(theme.mode()).toBe(mode);
    expect(theme.palette()).toBe(palette);
  });

  it('applies and saves a new mode', () => {
    const storage = new MemoryStorage();
    const theme = start(storage);

    theme.setMode('light');

    expect(theme.mode()).toBe('light');
    expect(root.style.colorScheme).toBe('light');
    expect(JSON.parse(storage.getItem(themeKey)!)).toEqual({ mode: 'light', palette: 'azure' });
  });

  it('applies and saves a new color, keeping the mode', () => {
    const storage = stored('{"mode":"dark","palette":"azure"}');
    const theme = start(storage);

    theme.setPalette('rose');

    expect(root.dataset['palette']).toBe('rose');
    expect(root.style.colorScheme).toBe('dark');
    expect(JSON.parse(storage.getItem(themeKey)!)).toEqual({ mode: 'dark', palette: 'rose' });
  });

  it('keeps working with the defaults when the browser blocks storage', () => {
    const theme = start(new BlockedStorage());

    expect(theme.mode()).toBe('system');
    expect(() => theme.setMode('dark')).not.toThrow();
    expect(root.style.colorScheme).toBe('dark');
  });

  it('keeps working when the browser has no storage', () => {
    const theme = start(null);

    theme.setPalette('cyan');

    expect(root.dataset['palette']).toBe('cyan');
  });

  it('offers eight colors, azure first', () => {
    expect(palettes.map((palette) => palette.code)).toEqual(['azure', 'blue', 'cyan', 'green', 'violet', 'magenta', 'rose', 'orange']);
  });
});
