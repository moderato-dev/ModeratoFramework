import { Button, Dialog, Text } from '@moderato-dev/ui-contracts';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { use, useCallback, useEffect, useMemo, useSyncExternalStore, type ReactNode } from 'react';
import type { BffAuth, User } from './auth.js';
import { AuthContext, useShell, type AuthContextValue } from './context.js';
import { useIdleTimeout } from './idle.js';
import { showUser, userQueryKey } from './user-query.js';

/**
 * Loads the user from the BFF; without a session it navigates to login (the whole app needs a user).
 * Signs out after `idleTimeoutMinutes` without activity in any tab.
 */
export function AuthProvider({
  children,
  loading = null,
}: {
  children: ReactNode;
  loading?: ReactNode;
}) {
  const { auth, config } = useShell();
  if (!auth) {
    throw new Error(
      'AuthProvider needs the BFF client (ShellProvider auth); an app without sign-in renders none.',
    );
  }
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
  const { session } = useShell();
  const queryClient = useQueryClient();
  useEffect(() => {
    const stopWatching = session.start(() => queryClient.getQueryData<User | null>(userQueryKey));
    const stopListening = session.onSignedIn((user) => {
      showUser(queryClient, user);
    });
    return () => {
      stopWatching();
      stopListening();
    };
  }, [session, queryClient]);
  const { data: user, error } = useQuery({
    queryKey: userQueryKey,
    queryFn: ({ signal }) => auth.loadUser(signal),
    staleTime: Infinity,
    retry: false,
  });
  if (error) {
    throw error;
  }
  if (user === null) {
    auth.login();
    return loading;
  }
  if (user === undefined) {
    return loading;
  }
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
  const { session } = useShell();
  const logout = useCallback(() => {
    session.announceSignOut();
    auth.logout(user);
  }, [auth, user, session]);
  useIdleTimeout({ timeoutMs: idleTimeoutMs, onIdle: logout });
  const value = useMemo<AuthContextValue>(() => ({ user, logout }), [user, logout]);
  return (
    <AuthContext value={value}>
      {children}
      <SessionExpiredDialog />
    </AuthContext>
  );
}

/**
 * Shown over the page when the session is gone (an API 401, another tab signed out, a check on return to the tab).
 * The page stays, so a form keeps its input; "Sign in" opens the login in a new tab that closes itself and tells this one (ADR-0047).
 */
function SessionExpiredDialog() {
  const { session, messages } = useShell();
  const expired = useSyncExternalStore(session.subscribe, session.isExpired);
  const text = messages.sessionExpired;
  if (!expired) {
    return null;
  }
  return (
    <Dialog
      isOpen
      onOpenChange={() => undefined}
      isDismissable={false}
      role="alertdialog"
      title={text.title}
      actions={<Button onPress={session.signIn}>{text.signIn}</Button>}
    >
      <Text>{text.body}</Text>
    </Dialog>
  );
}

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
