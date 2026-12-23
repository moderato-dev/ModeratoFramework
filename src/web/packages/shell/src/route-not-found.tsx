import { PageNotFound } from './page-not-found.js';
import { useFreshQueries } from './use-fresh-queries.js';

/** A page whose data the API does not know (404), inside the layout. */
export function RouteNotFound() {
  useFreshQueries();
  return <PageNotFound />;
}
