import type { DemoSearch } from '../search.js';
import { getDemoQuery, listDemoQuery } from './generated/demo/index.js';

/** Query keys start with 'demo' (generated scope): invalidate `demoQueries.all()` after a change. */
export { demoQueries } from './generated/demo/index.js';

export const listDemo = (search: DemoSearch) =>
  listDemoQuery({
    page: search.page,
    pageSize: search.pageSize,
    ...(search.q ? { search: search.q } : {}),
  });

export const getDemo = getDemoQuery;
