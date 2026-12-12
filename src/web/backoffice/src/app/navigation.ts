import { SessionUser } from './session/session.service';

export interface NavigationEntry {
  label: string;
  path: string;
  icon: string;
  description: string;
}

export const homeEntry: NavigationEntry = { label: 'Home', path: '/', icon: 'home', description: 'Start here.' };

const tenantsEntry: NavigationEntry = { label: 'Tenants', path: '/tenants', icon: 'storefront', description: 'Create and list the shops on the platform.' };

const usersEntry: NavigationEntry = { label: 'Users', path: '/users', icon: 'group', description: 'Add staff users and disable their accounts.' };

const accessEntry: NavigationEntry = {
  label: 'Access',
  path: '/access',
  icon: 'admin_panel_settings',
  description: 'Give and remove roles in every service.',
};

const productsEntry: NavigationEntry = { label: 'Products', path: '/products', icon: 'inventory_2', description: 'Create and edit the products you sell.' };

const warehousesEntry: NavigationEntry = { label: 'Warehouses', path: '/warehouses', icon: 'warehouse', description: 'Manage the places that hold your stock.' };

const stockEntry: NavigationEntry = { label: 'Stock', path: '/stock', icon: 'inventory', description: 'Receive and adjust stock, and see its history.' };

const currenciesEntry: NavigationEntry = { label: 'Currencies', path: '/currencies', icon: 'payments', description: 'Choose the currencies your prices use.' };

export const allEntries: readonly NavigationEntry[] = [homeEntry, tenantsEntry, usersEntry, accessEntry, productsEntry, warehousesEntry, stockEntry, currenciesEntry];

export function entriesFor(user: SessionUser | null): NavigationEntry[] {
  return user?.userType === 'platform' ? [homeEntry, tenantsEntry] : [homeEntry, usersEntry, accessEntry, productsEntry, warehousesEntry, stockEntry, currenciesEntry];
}
