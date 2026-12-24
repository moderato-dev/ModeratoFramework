import type { ReactNode } from 'react';
import { useShell } from './context.js';
import { LoadUser } from './load-user.js';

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
