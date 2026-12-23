import { useQueryErrorResetBoundary } from '@tanstack/react-query';
import { useEffect } from 'react';

/** For an error page: without the reset a query that failed shows its cached error again instead of asking the API. */
export function useFreshQueries(): void {
  const { reset } = useQueryErrorResetBoundary();
  useEffect(() => {
    reset();
  }, [reset]);
}
