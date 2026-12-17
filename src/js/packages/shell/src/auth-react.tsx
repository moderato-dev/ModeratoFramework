import { useQuery } from '@tanstack/react-query';
import { use, useCallback, useMemo, type ReactNode } from 'react';
import type { BffAuth, User } from './auth.js';
import { AuthContext, useShell, type AuthContextValue } from './context.js';
import { useIdleTimeout } from './idle.js';

export const userQueryKey = ['moderato', 'user'] as const;

/**
 * Loads the user from the BFF; without a session it navigates to login (the whole app needs a user).
 * Signs out after `idleTimeoutMinutes` without activity in any tab.
 */
export function AuthProvider({ children, loading = null }: { children: ReactNode; loading?: ReactNode }) {
  const { auth, config } = useShell();
  if (!auth)
    throw new Error('AuthProvider needs the BFF client (ShellProvider auth); an app without sign-in renders none.');
  return (
    <LoadUser auth={auth} idleTimeoutMs={config.idleTimeoutMinutes * 60_000} loading={loading}>
      {children}
    </LoadUser>
  );
}

function LoadUser({
  auth,
  idleTimeoutMs,
  loading,
  children,
}: {
  auth: BffAuth;
  idleTimeoutMs: number;
  loading: ReactNode;
  children: ReactNode;
}) {
  const { data: user, error } = useQuery({
    queryKey: userQueryKey,
    queryFn: ({ signal }) => auth.loadUser(signal),
    staleTime: Infinity,
    retry: false,
  });
  if (error) throw error;
  if (user === null) {
    auth.login();
    return loading;
  }
  if (user === undefined) return loading;
  return (
    <SignedIn auth={auth} user={user} idleTimeoutMs={idleTimeoutMs}>
      {children}
    </SignedIn>
  );
}

function SignedIn({
  auth,
  user,
  idleTimeoutMs,
  children,
}: {
  auth: BffAuth;
  user: User;
  idleTimeoutMs: number;
  children: ReactNode;
}) {
  const logout = useCallback(() => {
    auth.logout(user);
  }, [auth, user]);
  useIdleTimeout({ timeoutMs: idleTimeoutMs, onIdle: logout });
  const value = useMemo<AuthContextValue>(() => ({ user, logout }), [user, logout]);
  return <AuthContext value={value}>{children}</AuthContext>;
}

/** The signed-in user and sign-out. Throws in an app without sign-in: there is no user. */
export function useAuth(): AuthContextValue {
  const { auth } = useShell();
  const value = use(AuthContext);
  if (value) return value;
  if (!auth) throw new Error('useAuth: this app runs without sign-in (no user, no BFF; ADR-0036 none).');
  throw new Error('useAuth needs the AuthProvider (startApp renders it).');
}

/** The current user's permissions; `'all'` without sign-in (no user: the anonymous API decides). */
export function usePermissions(): ReadonlySet<string> | 'all' {
  const { auth } = useShell();
  const value = use(AuthContext);
  if (value) return value.user.permissions;
  if (!auth) return 'all';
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
