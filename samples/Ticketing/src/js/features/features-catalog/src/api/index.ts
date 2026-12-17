import { queryScope } from '@moderato-dev/api';
import { appApi } from '@moderato-dev/shell';
import type { paths } from './schema.gen.js';

/** The feature's typed client: same instance as the rest of the app (CSRF, traceparent, 401 → login). */
export const api = appApi<paths>();

/** Query keys start with 'catalog': invalidate `catalogQueries.all()` after a change. */
export const catalogQueries = queryScope(api, 'catalog');

/** The lookup has no state filter: the page keeps what is on sale (100 is the largest page). */
export const findPerformances = catalogQueries.query('performances', '/api/catalog/performances', { body: { page: 1, pageSize: 100 } });

export const getPerformance = (performanceId: string) =>
  catalogQueries.get('performance', '/api/catalog/performances/{performanceId}', { params: { path: { performanceId } } });
