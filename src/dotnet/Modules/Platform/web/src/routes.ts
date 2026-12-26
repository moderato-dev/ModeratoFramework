import { lazyPage, listSearch, loadFile, rootRoute, urlState } from '@moderato-dev/shell';
import { createRoute } from '@tanstack/react-router';
import { z } from 'zod/mini';
import { deadLetterKinds } from './lib/platformPermissions.js';

const deadLettersSearch = listSearch({ filters: { kind: z.enum(deadLetterKinds) } });

export const deadLettersRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'platform/dead-letters',
  ...urlState(deadLettersSearch),
  loaderDeps: ({ search }) => search,
  loader: async ({ context, deps }) => {
    const { findDeadLetters } = await loadFile(() => import('./queries.js'));
    return context.queryClient.query({ ...findDeadLetters(deps), staleTime: 'static' });
  },
  component: lazyPage(
    () => import('./pages/DeadLettersPage/DeadLettersPage.js'),
    'DeadLettersPage',
  ),
});
