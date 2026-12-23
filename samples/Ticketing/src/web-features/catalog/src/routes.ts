import { listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent, stripSearchParams } from '@tanstack/react-router';
import { getPerformanceQuery } from '@ticketing/api/catalog';
import { findPerformancesOnSale } from './queries.js';

/** The list's URL state: `?page=2&pageSize=50` (ADR-0056). */
const catalogSearch = listSearch();

export const catalogListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'catalog',
  validateSearch: catalogSearch,
  search: { middlewares: [stripSearchParams(listDefaults(catalogSearch))] },
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) =>
    context.queryClient.query({ ...findPerformancesOnSale(deps), staleTime: 'static' }),
  component: lazyRouteComponent(
    () => import('./pages/CatalogListPage/CatalogListPage.js'),
    'CatalogListPage',
  ),
});

export const catalogDetailRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'catalog/$performanceId',
  loader: ({ context, params }) =>
    context.queryClient.query({
      ...getPerformanceQuery(params.performanceId),
      staleTime: 'static',
    }),
  component: lazyRouteComponent(
    () => import('./pages/CatalogDetailPage/CatalogDetailPage.js'),
    'CatalogDetailPage',
  ),
});
