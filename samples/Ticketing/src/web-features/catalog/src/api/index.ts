import { queryScope } from '@moderato-dev/api';
import { findPerformances as findPerformancesRequest, getPerformance as getPerformanceRequest } from './generated/index.js';

/** Query keys start with 'catalog': invalidate `catalogQueries.all()` after a change. */
export const catalogQueries = queryScope('catalog');

/** The lookup has no state filter: the page keeps what is on sale (100 is the largest page). */
export const findPerformances = catalogQueries.queryOptions(
  'performances',
  (init) => findPerformancesRequest({ page: 1, pageSize: 100 }, init),
  [],
);

export const getPerformance = (performanceId: string) =>
  catalogQueries.queryOptions('performance', (init) => getPerformanceRequest(performanceId, init), [performanceId]);
