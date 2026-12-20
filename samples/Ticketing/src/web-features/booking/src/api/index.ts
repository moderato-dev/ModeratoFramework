import { queryScope } from '@moderato-dev/api';
import {
  findOrders,
  getOrder as getOrderRequest,
  getPaymentForOrder,
  getPerformance as getPerformanceRequest,
  getSeatMap as getSeatMapRequest,
} from './generated/index.js';

/** Query keys start with 'booking': invalidate `bookingQueries.all()` after a change. */
export const bookingQueries = queryScope('booking');

export const getSeatMap = (performanceId: string) =>
  bookingQueries.queryOptions('seat-map', (init) => getSeatMapRequest(performanceId, init), [performanceId]);

export const getPerformance = (performanceId: string) =>
  bookingQueries.queryOptions('performance', (init) => getPerformanceRequest(performanceId, init), [performanceId]);

export const getOrder = (orderId: string) =>
  bookingQueries.queryOptions('order', (init) => getOrderRequest(orderId, init), [orderId]);

export const getPayment = (orderId: string) =>
  bookingQueries.queryOptions('payment', (init) => getPaymentForOrder(orderId, init), [orderId]);

export const findMyOrders = (customerId: string, page: number) =>
  bookingQueries.queryOptions('my-orders', (init) => findOrders({ customerId, page, pageSize: 25 }, init), [customerId, page]);
