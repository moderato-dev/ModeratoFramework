import { listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent, stripSearchParams } from '@tanstack/react-router';

/** A list page's URL state: `?page=2&pageSize=50` (ADR-0056). */
const listPage = listSearch();

export const hallsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/halls',
  validateSearch: listPage,
  search: { middlewares: [stripSearchParams(listDefaults(listPage))] },
  component: lazyRouteComponent(() => import('./pages/HallsPage/HallsPage.js'), 'HallsPage'),
});

export const performancesRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/performances',
  validateSearch: listPage,
  search: { middlewares: [stripSearchParams(listDefaults(listPage))] },
  component: lazyRouteComponent(
    () => import('./pages/PerformancesPage/PerformancesPage.js'),
    'PerformancesPage',
  ),
});

export const performanceRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/performances/$performanceId',
  component: lazyRouteComponent(
    () => import('./pages/PerformancePage/PerformancePage.js'),
    'PerformancePage',
  ),
});

export const discountCodesRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/discount-codes',
  validateSearch: listPage,
  search: { middlewares: [stripSearchParams(listDefaults(listPage))] },
  component: lazyRouteComponent(
    () => import('./pages/DiscountCodesPage/DiscountCodesPage.js'),
    'DiscountCodesPage',
  ),
});

export const paymentsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/payments',
  validateSearch: listPage,
  search: { middlewares: [stripSearchParams(listDefaults(listPage))] },
  component: lazyRouteComponent(
    () => import('./pages/PaymentsPage/PaymentsPage.js'),
    'PaymentsPage',
  ),
});
