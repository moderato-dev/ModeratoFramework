import { queryScope } from '@moderato-dev/api';
import { appApi } from '@moderato-dev/shell';
import type { DemoSearch } from '../search.js';
import type { paths } from './schema.gen.js';

/** The feature's typed client: same instance as the rest of the app (CSRF, traceparent, 401 → login). */
export const api = appApi<paths>();

/** Query keys start with 'demo': invalidate `demoQueries.all()` after a change. */
export const demoQueries = queryScope(api, 'demo');

export const listDemo = ({ page, pageSize, q }: DemoSearch) =>
  demoQueries.get('list', '/api/demo', { params: { query: { page, pageSize, ...(q ? { search: q } : {}) } } });

export const getDemo = (id: string) => demoQueries.get('detail', '/api/demo/{id}', { params: { path: { id } } });
