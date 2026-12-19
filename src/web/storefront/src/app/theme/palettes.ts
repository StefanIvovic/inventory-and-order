export type ThemeMode = 'light' | 'dark' | 'system';

export interface ThemeModeOption {
  code: ThemeMode;
  name: string;
  icon: string;
}

export interface Palette {
  code: string;
  name: string;
}

export const themeModes: readonly ThemeModeOption[] = [
  { code: 'light', name: 'Light', icon: 'light_mode' },
  { code: 'dark', name: 'Dark', icon: 'dark_mode' },
  { code: 'system', name: 'System', icon: 'contrast' },
];

export const palettes: readonly Palette[] = [
  { code: 'azure', name: 'Azure' },
  { code: 'blue', name: 'Blue' },
  { code: 'cyan', name: 'Cyan' },
  { code: 'green', name: 'Green' },
  { code: 'violet', name: 'Violet' },
  { code: 'magenta', name: 'Magenta' },
  { code: 'rose', name: 'Rose' },
  { code: 'orange', name: 'Orange' },
];

export const defaultMode: ThemeMode = 'system';

export const defaultPalette = 'azure';
