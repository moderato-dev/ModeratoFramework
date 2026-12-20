import { queryScope } from '@moderato-dev/api';
import {
  findDiscountCodes as findDiscountCodesRequest,
  findPayments as findPaymentsRequest,
  findPerformances as findPerformancesRequest,
  getHall as getHallRequest,
  getPerformance as getPerformanceRequest,
  listHalls as listHallsRequest,
} from './generated/index.js';

/** Query keys start with 'backoffice': invalidate `backofficeQueries.all()` after a change. */
export const backofficeQueries = queryScope('backoffice');

export const listHalls = (page: number) =>
  backofficeQueries.queryOptions('halls', (init) => listHallsRequest({ Page: page, PageSize: 25 }, init), [page]);
export const getHall = (hallId: string) =>
  backofficeQueries.queryOptions('hall', (init) => getHallRequest(hallId, init), [hallId]);

export const findPerformances = (page: number) =>
  backofficeQueries.queryOptions('performances', (init) => findPerformancesRequest({ page, pageSize: 25 }, init), [page]);
/** Halls for the hall picker of the schedule form. */
export const allHalls = backofficeQueries.queryOptions(
  'halls-all',
  (init) => listHallsRequest({ Page: 1, PageSize: 100 }, init),
  [],
);
export const getPerformance = (performanceId: string) =>
  backofficeQueries.queryOptions('performance', (init) => getPerformanceRequest(performanceId, init), [performanceId]);

export const findDiscountCodes = (page: number) =>
  backofficeQueries.queryOptions('discount-codes', (init) => findDiscountCodesRequest({ page, pageSize: 25 }, init), [page]);

export const findPayments = (page: number) =>
  backofficeQueries.queryOptions('payments', (init) => findPaymentsRequest({ page, pageSize: 25 }, init), [page]);
