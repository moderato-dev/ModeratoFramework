import { useQueryErrorResetBoundary } from '@tanstack/react-query';
import { useEffect } from 'react';

/** For an error page: a failed query still in use elsewhere (a layout) stays cached; the next page may ask for it again. */
export function useQueryReset(): void {
  const { reset } = useQueryErrorResetBoundary();
  useEffect(reset, [reset]);
}
