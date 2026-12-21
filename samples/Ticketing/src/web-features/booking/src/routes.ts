import { defineSearch, rootRoute, searchParam } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent } from '@tanstack/react-router';

export const ordersSearch = defineSearch({ page: searchParam.integer({ default: 1, min: 1 }) });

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
