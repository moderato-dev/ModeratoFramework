import { queryScope } from '@moderato/api';
import { appApi } from '@moderato/shell';
import type { paths } from './schema.gen.js';

/** The feature's typed client: same instance as the rest of the app (CSRF, traceparent, 401 → login). */
export const api = appApi<paths>();

/** Query keys start with 'backoffice': invalidate `backofficeQueries.all()` after a change. */
export const backofficeQueries = queryScope(api, 'backoffice');

export const listHalls = (page: number) =>
  backofficeQueries.get('halls', '/catalog/halls', { params: { query: { Page: page, PageSize: 25 } } });
export const getHall = (hallId: string) => backofficeQueries.get('hall', '/catalog/halls/{hallId}', { params: { path: { hallId } } });

export const findPerformances = (page: number) =>
  backofficeQueries.query('performances', '/catalog/performances', { body: { page, pageSize: 25 } });
/** Halls for the hall picker of the schedule form. */
export const allHalls = backofficeQueries.get('halls-all', '/catalog/halls', { params: { query: { Page: 1, PageSize: 100 } } });
export const getPerformance = (performanceId: string) =>
  backofficeQueries.get('performance', '/catalog/performances/{performanceId}', { params: { path: { performanceId } } });

export const findDiscountCodes = (page: number) =>
  backofficeQueries.query('discount-codes', '/reservations/discount-codes', { body: { page, pageSize: 25 } });

export const findPayments = (page: number) => backofficeQueries.query('payments', '/payments', { body: { page, pageSize: 25 } });
