import { useShell } from './context.js';
import { PageFileError } from './lazy-page.js';
import { OutOfDateProblem } from './out-of-date-problem.js';
import { PageFileProblem } from './page-file-problem.js';
import { ProblemAlert } from './problem-alert.js';

/**
 * Shows an error as an alert with the backend's trace id and, when it can help, a retry. After a deploy (a page file
 * that is gone, a call another version answered) it offers a refresh instead (ADR-0046).
 */
export function ProblemView({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { version } = useShell();
  if (error instanceof PageFileError) {
    return <PageFileProblem onRetry={onRetry} />;
  }
  if (version.isOutOfDate(error)) {
    return <OutOfDateProblem />;
  }
  return <ProblemAlert error={error} onRetry={onRetry} />;
}
