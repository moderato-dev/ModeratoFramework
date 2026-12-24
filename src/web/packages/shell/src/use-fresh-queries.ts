import { useQueryClient, useQueryErrorResetBoundary } from '@tanstack/react-query';
import { useEffect } from 'react';

/** For an error page: forgets what failed, else the page shows its cached error again instead of asking the API. */
export function useFreshQueries(): void {
  const queryClient = useQueryClient();
  const { reset } = useQueryErrorResetBoundary();
  useEffect(() => {
    const cache = queryClient.getQueryCache();
    const forgetFailed = () => {
      queryClient.removeQueries({
        type: 'inactive',
        predicate: ({ state }) => state.status === 'error' && state.data === undefined,
      });
    };
    forgetFailed();
    // A failed query that is still in use elsewhere (a layout) stays; the next page may ask for it again.
    reset();
    // The page's other queries can fail after the first one already brought the user here.
    return cache.subscribe((event) => {
      if (event.type === 'updated' && event.action.type === 'error') {
        forgetFailed();
      }
    });
  }, [queryClient, reset]);
}
