import { rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent } from '@tanstack/react-router';
import { validatePageSearch } from './search.js';

export const hallsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/halls',
  validateSearch: validatePageSearch,
  component: lazyRouteComponent(() => import('./pages/HallsPage.js'), 'HallsPage'),
});

export const performancesRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/performances',
  validateSearch: validatePageSearch,
  component: lazyRouteComponent(() => import('./pages/PerformancesPage.js'), 'PerformancesPage'),
});

export const performanceRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/performances/$performanceId',
  component: lazyRouteComponent(() => import('./pages/PerformancePage.js'), 'PerformancePage'),
});

export const discountCodesRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/discount-codes',
  validateSearch: validatePageSearch,
  component: lazyRouteComponent(() => import('./pages/DiscountCodesPage.js'), 'DiscountCodesPage'),
});

export const paymentsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/payments',
  validateSearch: validatePageSearch,
  component: lazyRouteComponent(() => import('./pages/PaymentsPage.js'), 'PaymentsPage'),
});
