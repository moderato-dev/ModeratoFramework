import { PageNotFound } from './page-not-found.js';
import { useQueryReset } from './use-query-reset.js';

/** A page whose data the API does not know (404), inside the layout. */
export function RouteNotFound() {
  useQueryReset();
  return <PageNotFound />;
}
