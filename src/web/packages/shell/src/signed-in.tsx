import { useCallback, useMemo, type ReactNode } from 'react';
import type { BffAuth, User } from './auth.js';
import { AuthContext, useShell, type AuthContextValue } from './context.js';
import { LockScreen } from './lock-screen.js';
import { useScreenLock } from './screen-lock.js';
import { SessionExpiredDialog } from './session-expired-dialog.js';
import { StepUpDialog } from './step-up-dialog.js';

export function SignedIn({
  auth,
  user,
  children,
}: {
  auth: BffAuth;
  user: User;
  children: ReactNode;
}) {
  const { session } = useShell();
  const logout = useCallback(() => {
    session.announceSignOut();
    auth.logout(user);
  }, [auth, user, session]);
  const isLocked = useScreenLock(user);
  const value = useMemo<AuthContextValue>(() => ({ user, logout }), [user, logout]);
  return (
    <AuthContext value={value}>
      {children}
      {/* The lock asks for the sign-in too, when the session ended behind it. */}
      {isLocked ? (
        <LockScreen />
      ) : (
        <>
          <StepUpDialog />
          <SessionExpiredDialog />
        </>
      )}
    </AuthContext>
  );
}
