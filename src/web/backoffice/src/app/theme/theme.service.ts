import { DOCUMENT, Injectable, InjectionToken, computed, inject, signal } from '@angular/core';
import { ThemeMode, defaultMode, defaultPalette, palettes, themeModes } from './palettes';

export type ThemeStorage = Pick<Storage, 'getItem' | 'setItem'>;

interface ThemeChoice {
  mode: ThemeMode;
  palette: string;
}

export const themeKey = 'backoffice.theme';

export const THEME_STORAGE = new InjectionToken<ThemeStorage | null>('THEME_STORAGE', {
  providedIn: 'root',
  factory: () => {
    try {
      return inject(DOCUMENT).defaultView?.localStorage ?? null;
    } catch {
      return null;
    }
  },
});

function parse(raw: string | null): unknown {
  if (raw === null) {
    return null;
  }

  try {
    return JSON.parse(raw) as unknown;
  } catch {
    return null;
  }
}

function asChoice(raw: string | null): ThemeChoice {
  const value = parse(raw);
  const fields = typeof value === 'object' && value !== null && !Array.isArray(value) ? (value as Record<string, unknown>) : {};
  const mode = themeModes.find((option) => option.code === fields['mode'])?.code ?? defaultMode;
  const palette = palettes.find((option) => option.code === fields['palette'])?.code ?? defaultPalette;
  return { mode, palette };
}

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly root = inject(DOCUMENT).documentElement;
  private readonly storage = inject(THEME_STORAGE);
  private readonly choice = signal(this.read());

  readonly mode = computed(() => this.choice().mode);
  readonly palette = computed(() => this.choice().palette);

  constructor() {
    this.apply(this.choice());
  }

  setMode(mode: ThemeMode): void {
    this.choose({ ...this.choice(), mode });
  }

  setPalette(palette: string): void {
    this.choose({ ...this.choice(), palette });
  }

  private choose(choice: ThemeChoice): void {
    this.choice.set(choice);
    this.apply(choice);
    try {
      this.storage?.setItem(themeKey, JSON.stringify(choice));
    } catch {
      return;
    }
  }

  private read(): ThemeChoice {
    try {
      return asChoice(this.storage?.getItem(themeKey) ?? null);
    } catch {
      return asChoice(null);
    }
  }

  private apply(choice: ThemeChoice): void {
    this.root.style.colorScheme = choice.mode === 'system' ? 'light dark' : choice.mode;
    this.root.dataset['palette'] = choice.palette;
  }
}
