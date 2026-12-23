import { useRouter } from '@tanstack/react-router';
import { ProblemView } from './problem-view.js';
import { useFreshQueries } from './use-fresh-queries.js';

/** Any error of a page, inside the layout; the retry runs its loader and queries again. */
export function RouteProblem({ error, reset }: { error: unknown; reset: () => void }) {
  const router = useRouter();
  useFreshQueries();
  return (
    <ProblemView
      error={error}
      onRetry={() => {
        void router.invalidate().then(reset);
      }}
    />
  );
}
