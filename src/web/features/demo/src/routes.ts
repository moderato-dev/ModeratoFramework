import { lazyPage, listSearch, rootRoute, urlState } from '@moderato-dev/shell';
import { createRoute } from '@tanstack/react-router';
import { getDemo, listDemo } from './api/index.js';

// Sortable once the API sorts: `listSearch(['Name'], { sort: 'Name' })`.
const demoSearch = listSearch();

/** Lazy pages: each page is its own chunk, loaded on navigation (and preloaded on hover). */
export const demoListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'demo',
  ...urlState(demoSearch),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) =>
    context.queryClient.query({ ...listDemo(deps), staleTime: 'static' }),
  component: lazyPage(() => import('./pages/DemoListPage/DemoListPage.js'), 'DemoListPage'),
});

export const demoDetailRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'demo/$id',
  loader: ({ context, params }) =>
    context.queryClient.query({ ...getDemo(params.id), staleTime: 'static' }),
  component: lazyPage(() => import('./pages/DemoDetailPage/DemoDetailPage.js'), 'DemoDetailPage'),
});
