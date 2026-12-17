import { queryScope } from '@moderato-dev/api';
import { appApi } from '@moderato-dev/shell';
import type { paths } from './schema.gen.js';

/** The feature's typed client: same instance as the rest of the app (CSRF, traceparent, 401 → login). */
export const api = appApi<paths>();

/** Query keys start with 'booking': invalidate `bookingQueries.all()` after a change. */
export const bookingQueries = queryScope(api, 'booking');

export const getSeatMap = (performanceId: string) =>
  bookingQueries.get('seat-map', '/api/reservations/performances/{performanceId}/seat-map', { params: { path: { performanceId } } });

export const getPerformance = (performanceId: string) =>
  bookingQueries.get('performance', '/api/catalog/performances/{performanceId}', { params: { path: { performanceId } } });

export const getOrder = (orderId: string) => bookingQueries.get('order', '/api/reservations/orders/{orderId}', { params: { path: { orderId } } });

export const getPayment = (orderId: string) =>
  bookingQueries.get('payment', '/api/payments/orders/{orderId}/payment', { params: { path: { orderId } } });

export const findMyOrders = (customerId: string, page: number) =>
  bookingQueries.query('my-orders', '/api/reservations/orders', { body: { customerId, page, pageSize: 25 } });
