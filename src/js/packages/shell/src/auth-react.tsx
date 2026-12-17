import { useQuery } from '@tanstack/react-query';
import { use, useCallback, useMemo, type ReactNode } from 'react';
import { hasPermissions, type User } from './auth.js';
import { AuthContext, useShell, type AuthContextValue } from './context.js';
import { useIdleTimeout } from './idle.js';

export const userQueryKey = ['moderato', 'user'] as const;

/**
 * Loads the user from the BFF; without a session it navigates to login (the whole app needs a user).
 * Signs out after `idleTimeoutMinutes` without activity in any tab.
 */
export function AuthProvider({ children, loading = null }: { children: ReactNode; loading?: ReactNode }) {
  const { auth, config } = useShell();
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
    <SignedIn user={user} idleTimeoutMs={config.idleTimeoutMinutes * 60_000}>
      {children}
    </SignedIn>
  );
}

function SignedIn({ user, idleTimeoutMs, children }: { user: User; idleTimeoutMs: number; children: ReactNode }) {
  const { auth } = useShell();
  const logout = useCallback(() => {
    auth.logout(user);
  }, [auth, user]);
  useIdleTimeout({ timeoutMs: idleTimeoutMs, onIdle: logout });
  const value = useMemo<AuthContextValue>(() => ({ user, logout }), [user, logout]);
  return <AuthContext value={value}>{children}</AuthContext>;
}

export function useAuth(): AuthContextValue {
  const value = use(AuthContext);
  if (!value) throw new Error('useAuth needs the AuthProvider (startApp renders it).');
  return value;
}

/** Partial authorization: hide or disable what the user may not do. The API enforces it regardless. */
export function usePermission(...permissions: string[]): boolean {
  return hasPermissions(useAuth().user, ...permissions);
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
