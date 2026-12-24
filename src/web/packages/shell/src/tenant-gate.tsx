import type { ReactNode } from 'react';
import { NoTenantPage } from './no-tenant-page.js';
import { useAuth } from './use-auth.js';

/**
 * The app, or `noTenantPage` for a signed-in user without a tenant and without any permission. A user of the platform
 * has no tenant either, but permissions: the app stays.
 */
export function TenantGate({
  noTenantPage = <NoTenantPage />,
  children,
}: {
  noTenantPage?: ReactNode;
  children: ReactNode;
}) {
  const { user } = useAuth();
  const isWithoutTenant = user.isTenantMissing === true && user.permissions.size === 0;
  return isWithoutTenant && noTenantPage !== false ? noTenantPage : children;
}
