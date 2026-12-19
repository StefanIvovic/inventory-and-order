export interface NavigationEntry {
  label: string;
  path: string;
  icon: string;
  description: string;
}

export const homeEntry: NavigationEntry = { label: 'Home', path: '', icon: 'home', description: 'Start here.' };

export const productsEntry: NavigationEntry = { label: 'Products', path: 'products', icon: 'storefront', description: 'Browse the products on sale.' };

export const accountEntry: NavigationEntry = { label: 'Account', path: 'account', icon: 'person', description: 'See your account details.' };

export const areaEntries: readonly NavigationEntry[] = [productsEntry, accountEntry];

export function shopLink(shop: string | null, entry: NavigationEntry): string[] {
  return entry.path === '' ? ['/', shop ?? ''] : ['/', shop ?? '', entry.path];
}
