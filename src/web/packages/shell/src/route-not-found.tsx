import type { ApiProblem } from '@moderato-dev/api';
import { useShell } from './context.js';
import { OutOfDateProblem } from './out-of-date-problem.js';
import { PageNotFound } from './page-not-found.js';
import { useQueryReset } from './use-query-reset.js';

/** A page whose data the API does not know (404), inside the layout. The props are the fields of the error, if any. */
export function RouteNotFound(problem: Partial<ApiProblem>) {
  useQueryReset();
  return useShell().version.isOutOfDate(problem) ? <OutOfDateProblem /> : <PageNotFound />;
}
