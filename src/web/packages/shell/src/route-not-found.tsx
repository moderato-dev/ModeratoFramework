import type { ApiProblem } from '@moderato-dev/api';
import { useEffect } from 'react';
import { useShell } from './context.js';
import { OutOfDateProblem } from './out-of-date-problem.js';
import { PageNotFound } from './page-not-found.js';
import { startPageInstead } from './unit-switch.js';
import { useQueryReset } from './use-query-reset.js';

/** A page whose data the API does not know (404), inside the layout; just after a switch to another unit: its start page instead. The props are the fields of the error, if any. */
export function RouteNotFound(problem: Partial<ApiProblem>) {
  useQueryReset();
  const { version } = useShell();
  const start = startPageInstead();
  useEffect(() => {
    if (start !== undefined) {
      window.location.replace(start);
    }
  }, [start]);
  if (start !== undefined) {
    return null;
  }

  return version.isOutOfDate(problem) ? <OutOfDateProblem /> : <PageNotFound />;
}
