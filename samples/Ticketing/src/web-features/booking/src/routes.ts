import { listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent, stripSearchParams } from '@tanstack/react-router';

/** The orders list's URL state: `?page=2` (ADR-0056). */
const ordersSearch = listSearch();

export const seatPickerRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'booking/performances/$performanceId',
  component: lazyRouteComponent(
    () => import('./pages/SeatPickerPage/SeatPickerPage.js'),
    'SeatPickerPage',
  ),
});

export const myOrdersRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'booking/orders',
  validateSearch: ordersSearch,
  search: { middlewares: [stripSearchParams(listDefaults(ordersSearch))] },
  component: lazyRouteComponent(
    () => import('./pages/MyOrdersPage/MyOrdersPage.js'),
    'MyOrdersPage',
  ),
});

export const orderRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'booking/orders/$orderId',
  component: lazyRouteComponent(() => import('./pages/OrderPage/OrderPage.js'), 'OrderPage'),
});
