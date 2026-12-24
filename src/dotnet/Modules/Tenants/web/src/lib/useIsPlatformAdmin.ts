import { useAuth } from '@moderato-dev/shell';
import { tenantsPermissions } from './tenantsPermissions.js';

/** A signed-in user of the platform (no tenant) who may see the tenants. */
export function useIsPlatformAdmin(): boolean {
  const { user } = useAuth();
  return user.tenantId === undefined && user.permissions.has(tenantsPermissions.read);
}
