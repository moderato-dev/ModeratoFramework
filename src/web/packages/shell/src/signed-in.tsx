import { useCallback, useMemo, type ReactNode } from 'react';
import type { BffAuth, User } from './auth.js';
import { AuthContext, useShell, type AuthContextValue } from './context.js';
import { useIdleTimeout } from './idle.js';
import { SessionExpiredDialog } from './session-expired-dialog.js';

export function SignedIn({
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
