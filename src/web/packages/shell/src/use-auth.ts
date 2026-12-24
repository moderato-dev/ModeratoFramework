import { use } from 'react';
import { AuthContext, useShell, type AuthContextValue } from './context.js';

/** The signed-in user and sign-out. Throws in an app without sign-in: there is no user. */
export function useAuth(): AuthContextValue {
  const { auth } = useShell();
  const value = use(AuthContext);
  if (value) {
    return value;
  }
  if (!auth) {
    throw new Error('useAuth: this app runs without sign-in (no user, no BFF; ADR-0036 none).');
  }
  throw new Error('useAuth needs the AuthProvider (startApp renders it).');
}

/** The current user's permissions; `'all'` without sign-in (no user: the anonymous API decides). */
export function usePermissions(): ReadonlySet<string> | 'all' {
  const { auth } = useShell();
  const value = use(AuthContext);
  if (value) {
    return value.user.permissions;
  }
  if (!auth) {
    return 'all';
  }
  throw new Error('usePermissions needs the AuthProvider (startApp renders it).');
}

/**
 * Partial authorization: hide or disable what the user may not do. The API enforces it regardless.
 * Without sign-in every check passes.
 */
export function usePermission(...permissions: string[]): boolean {
  const granted = usePermissions();
  return granted === 'all' || permissions.every((permission) => granted.has(permission));
}
