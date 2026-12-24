import type { ReactNode } from 'react';
import { usePermission } from './use-auth.js';

/** Renders its children only with every permission; otherwise the fallback. */
export function Authorized({
  permission,
  children,
  fallback = null,
}: {
  permission: string | string[];
  children: ReactNode;
  fallback?: ReactNode;
}) {
  const allowed = usePermission(...(Array.isArray(permission) ? permission : [permission]));
  return allowed ? children : fallback;
}
