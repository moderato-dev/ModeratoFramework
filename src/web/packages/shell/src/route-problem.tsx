import { useRouter } from '@tanstack/react-router';
import { useCallback, useEffect } from 'react';
import { useShell } from './context.js';
import { ProblemView } from './problem-view.js';
import { useFreshQueries } from './use-fresh-queries.js';

/** Any error of a page, inside the layout; a retry or a new sign-in runs its loader and queries again. */
export function RouteProblem({ error, reset }: { error: unknown; reset: () => void }) {
  const router = useRouter();
  const { session } = useShell();
  useFreshQueries();
  const reload = useCallback(() => {
    void router.invalidate().then(reset);
  }, [router, reset]);
  // The page is not on screen, so its queries have no observer that could load them again.
  useEffect(() => session.onSignedIn(reload), [session, reload]);
  return <ProblemView error={error} onRetry={reload} />;
}
