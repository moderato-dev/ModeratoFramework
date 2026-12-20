import { rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent } from '@tanstack/react-router';
import { getPerformanceQuery } from '@ticketing/api/catalog';
import { findPerformances } from './queries.js';

/** Lazy pages: each page is its own chunk, loaded on navigation (and preloaded on hover). */
export const catalogListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'catalog',
  loader: ({ context }) => context.queryClient.query({ ...findPerformances, staleTime: 'static' }),
  component: lazyRouteComponent(() => import('./pages/CatalogListPage/CatalogListPage.js'), 'CatalogListPage'),
});

export const catalogDetailRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'catalog/$performanceId',
  loader: ({ context, params }) => context.queryClient.query({ ...getPerformanceQuery(params.performanceId), staleTime: 'static' }),
  component: lazyRouteComponent(() => import('./pages/CatalogDetailPage/CatalogDetailPage.js'), 'CatalogDetailPage'),
});
