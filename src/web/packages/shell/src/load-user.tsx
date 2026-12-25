import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, type ReactNode } from 'react';
import type { BffAuth, User } from './auth.js';
import { useShell } from './context.js';
import { showUser, userQueryKey } from './user-query.js';
import { SignedIn } from './signed-in.js';

export function LoadUser({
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
    // Thrown below; the query's own throw would not load again after a retry in the error boundary.
    throwOnError: false,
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
