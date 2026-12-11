import { RoleList } from '../../roles/roles-api';
import { tenantRoles } from '../../roles/testing/tenant-roles';
import { AccessService } from '../access-services';
import { StaffMember } from '../access-api';

export const identity: AccessService = { label: 'Identity', url: '/api/identity' };
export const product: AccessService = { label: 'Product', url: '/api/product' };
export const inventory: AccessService = { label: 'Inventory', url: '/api/inventory' };
export const warehouse: AccessService = { label: 'Warehouse', url: '/api/warehouse' };

export const identityRoles: RoleList = tenantRoles;

export const productRoles: RoleList = {
  roles: [
    { name: 'product.administrator', displayName: 'Administrator', permissions: [{ name: 'product.products.manage', displayName: 'Manage products' }] },
    { name: 'product.viewer', displayName: 'Viewer', permissions: [{ name: 'product.products.view', displayName: 'View products' }] },
  ],
  canAssign: true,
};

export const inventoryRoles: RoleList = {
  roles: [
    { name: 'inventory.manager', displayName: 'Manager', permissions: [{ name: 'inventory.roles.assign', displayName: 'Assign roles' }] },
    { name: 'inventory.operator', displayName: 'Operator', permissions: [{ name: 'inventory.stock.manage', displayName: 'Manage stock' }] },
    { name: 'inventory.viewer', displayName: 'Viewer', permissions: [{ name: 'inventory.stock.view', displayName: 'View stock' }] },
  ],
  canAssign: true,
};

export const warehouseRoles: RoleList = {
  roles: [{ name: 'warehouse.keeper', displayName: 'Keeper', permissions: [{ name: 'warehouse.bins.manage', displayName: 'Manage bins' }] }],
  canAssign: true,
};

export function member(email: string | null, roles: string[] = [], id = email ?? 'no-email'): StaffMember {
  return { id, email, roles, actions: { canAssignRoles: true } };
}

export const forbidden = { status: 403, code: 'permission-denied', title: 'Forbidden' };
