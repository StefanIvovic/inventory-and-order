import { InjectionToken } from '@angular/core';
import { Role } from '../roles/roles-api';

export interface AccessService {
  label: string;
  url: string;
}

export const accessServices: readonly AccessService[] = [
  { label: 'Identity', url: '/api/identity' },
  { label: 'Product', url: '/api/product' },
  { label: 'Inventory', url: '/api/inventory' },
  { label: 'Order', url: '/api/order' },
];

export const AccessServices = new InjectionToken<readonly AccessService[]>('AccessServices', {
  providedIn: 'root',
  factory: () => accessServices,
});

export interface AccessSection {
  service: AccessService;
  roles: Role[];
}
