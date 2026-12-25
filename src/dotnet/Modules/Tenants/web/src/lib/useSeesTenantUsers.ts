import { useAuth } from '@moderato-dev/shell';
import { tenantsPermissions } from './tenantsPermissions.js';

/** The page of a tenant has users: the app keeps them per tenant and this user may see them. */
export function useSeesTenantUsers(): boolean {
  return useAuth().user.permissions.has(tenantsPermissions.usersRead);
}
