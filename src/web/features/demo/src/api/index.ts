import { queryScope } from '@moderato-dev/api';
import type { DemoSearch } from '../search.js';
import { getDemo as getDemoRequest, listDemo as listDemoRequest } from './generated/index.js';

/** Query keys start with 'demo': invalidate `demoQueries.all()` after a change. */
export const demoQueries = queryScope('demo');

export const listDemo = (search: DemoSearch) =>
  demoQueries.queryOptions(
    'list',
    (init) =>
      listDemoRequest(
        { page: search.page, pageSize: search.pageSize, ...(search.q ? { search: search.q } : {}) },
        init,
      ),
    [search],
  );

export const getDemo = (id: string) => demoQueries.queryOptions('detail', (init) => getDemoRequest(id, init), [id]);
