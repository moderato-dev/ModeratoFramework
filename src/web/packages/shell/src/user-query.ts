import { hashKey, type QueryClient } from '@tanstack/react-query';
import type { User } from './auth.js';

export const userQueryKey = ['moderato', 'user'] as const;

/** The same user in the same tenant: what is cached for one is right for the other. */
export const isSameUser = (a: User, b: User) => a.id === b.id && a.tenantId === b.tenantId;

/** The user a sign-in in another tab brought back. Someone else, or another tenant: nothing cached for the previous one stays. */
export function showUser(queryClient: QueryClient, user: User) {
  const previous = queryClient.getQueryData<User | null>(userQueryKey);
  if (!previous) {
    void queryClient.invalidateQueries({ queryKey: userQueryKey });
    return;
  }

  queryClient.setQueryData(userQueryKey, user);
  if (!isSameUser(previous, user)) {
    queryClient.getMutationCache().clear();
    // Reset, not clear: the queries on screen drop their data at once and load again as the new user.
    const userQueryHash = hashKey(userQueryKey);
    void queryClient.resetQueries({ predicate: (query) => query.queryHash !== userQueryHash });
    return;
  }

  // What the ended session refused loads now; a page that shows its problem instead reloads itself (RouteProblem).
  void queryClient.refetchQueries({
    type: 'active',
    predicate: (query) => query.state.status === 'error',
  });
}
