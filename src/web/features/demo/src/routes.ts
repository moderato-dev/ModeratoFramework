import { listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent, stripSearchParams } from '@tanstack/react-router';
import { getDemo, listDemo } from './api/index.js';

/** The list page's URL state: `?page=2&q=ada`. Sortable once the API sorts: `listSearch(['name'], { sort: 'name' })`. */
const demoSearch = listSearch();

/** Lazy pages: each page is its own chunk, loaded on navigation (and preloaded on hover). */
export const demoListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'demo',
  validateSearch: demoSearch,
  search: { middlewares: [stripSearchParams(listDefaults(demoSearch))] },
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) =>
    context.queryClient.query({ ...listDemo(deps), staleTime: 'static' }),
  component: lazyRouteComponent(
    () => import('./pages/DemoListPage/DemoListPage.js'),
    'DemoListPage',
  ),
});

export const demoDetailRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'demo/$id',
  loader: ({ context, params }) =>
    context.queryClient.query({ ...getDemo(params.id), staleTime: 'static' }),
  component: lazyRouteComponent(
    () => import('./pages/DemoDetailPage/DemoDetailPage.js'),
    'DemoDetailPage',
  ),
});
