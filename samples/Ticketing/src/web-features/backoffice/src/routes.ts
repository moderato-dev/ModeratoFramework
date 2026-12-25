import { lazyPage, listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, stripSearchParams } from '@tanstack/react-router';
import { PerformanceState } from '@ticketing/api/catalog';
import { z } from 'zod/mini';

/** A list page's URL state: `?page=2&pageSize=50` (ADR-0056). */
const listPage = listSearch();

const hallsPage = listSearch(['Name', 'Capacity'], { sort: 'Name' });
const performancesPage = listSearch({ filters: { state: z.enum(PerformanceState) } });

export const hallsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/halls',
  validateSearch: hallsPage,
  search: { middlewares: [stripSearchParams(listDefaults(hallsPage))] },
  component: lazyPage(() => import('./pages/HallsPage/HallsPage.js'), 'HallsPage'),
});

export const performancesRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/performances',
  validateSearch: performancesPage,
  search: { middlewares: [stripSearchParams(listDefaults(performancesPage))] },
  component: lazyPage(
    () => import('./pages/PerformancesPage/PerformancesPage.js'),
    'PerformancesPage',
  ),
});

export const performanceRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/performances/$performanceId',
  component: lazyPage(
    () => import('./pages/PerformancePage/PerformancePage.js'),
    'PerformancePage',
  ),
});

export const venueRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'venue',
  component: lazyPage(() => import('./pages/VenuePage/VenuePage.js'), 'VenuePage'),
});

export const discountCodesRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/discount-codes',
  validateSearch: listPage,
  search: { middlewares: [stripSearchParams(listDefaults(listPage))] },
  component: lazyPage(
    () => import('./pages/DiscountCodesPage/DiscountCodesPage.js'),
    'DiscountCodesPage',
  ),
});

export const paymentsRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'backoffice/payments',
  validateSearch: listPage,
  search: { middlewares: [stripSearchParams(listDefaults(listPage))] },
  component: lazyPage(() => import('./pages/PaymentsPage/PaymentsPage.js'), 'PaymentsPage'),
});
