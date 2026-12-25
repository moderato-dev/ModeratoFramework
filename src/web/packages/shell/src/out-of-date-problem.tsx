import { useShell } from './context.js';
import { RefreshAlert } from './refresh-alert.js';

/** Instead of the error of a call that a server of another version answered: the user cannot fix it here (ADR-0046). */
export function OutOfDateProblem({
  testId,
  scrollIntoViewFor,
}: {
  testId?: string | undefined;
  scrollIntoViewFor?: unknown;
}) {
  const { outOfDate } = useShell().messages;
  return (
    <RefreshAlert
      testId={testId}
      tone="danger"
      live="assertive"
      title={outOfDate.title}
      scrollIntoViewFor={scrollIntoViewFor}
    >
      {outOfDate.body}
    </RefreshAlert>
  );
}
