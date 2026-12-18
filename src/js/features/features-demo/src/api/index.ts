import { queryScope, type ApiRequestInit } from '@moderato-dev/api';
import { appFetch } from '@moderato-dev/shell';
import type { DemoSearch } from '../search.js';
import type { components } from './schema.gen.js';

type DemoResponse = components['schemas']['DemoResponse'];
type PagedDemo = components['schemas']['PagedResultOfDemoResponse'];

/** Query keys start with 'demo': invalidate `demoQueries.all()` after a change. */
export const demoQueries = queryScope('demo');

// Hand-written until the feature uses the generated client (S3 of #44): same shape as the generated functions.
const listDemoRequest = ({ page, pageSize, q }: DemoSearch, init?: ApiRequestInit) => {
  const query = new URLSearchParams({ page: String(page), pageSize: String(pageSize), ...(q ? { search: q } : {}) });
  return appFetch<PagedDemo>(`/api/demo?${query.toString()}`, init);
};
const getDemoRequest = (id: string, init?: ApiRequestInit) =>
  appFetch<DemoResponse>(`/api/demo/${encodeURIComponent(id)}`, init);

export const listDemo = (search: DemoSearch) =>
  demoQueries.queryOptions('list', (init) => listDemoRequest(search, init), [search]);

export const getDemo = (id: string) => demoQueries.queryOptions('detail', (init) => getDemoRequest(id, init), [id]);
