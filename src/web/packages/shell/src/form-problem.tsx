import { isApiProblem } from '@moderato-dev/api';
import { useMessageKeyFormatter } from '@moderato-dev/i18n';
import { Alert, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from './context.js';
import { describeError } from './messages.js';
import { OutOfDateProblem } from './out-of-date-problem.js';

/**
 * A failed save as one message above the form (`Form` `summary`): `<FormProblem error={save.error} />`. Renders nothing
 * without an error. Business problems show their text; a validation problem the schema did not catch shows the generic
 * `invalid` message (the shell logs it as a `validation-mismatch`); never mapped onto fields. A call another app version
 * answered: "this page is out of date" with a refresh (ADR-0046).
 */
export function FormProblem({
  error,
  title,
  testId,
}: {
  error: unknown;
  /** What the page adds to the problem's text (seats taken: "choose other seats"). */
  title?: string;
  testId?: string;
}) {
  const { messages, version } = useShell();
  const formatKey = useMessageKeyFormatter();
  if (error === null || error === undefined) {
    return null;
  }
  if (version.isOutOfDate(error)) {
    return <OutOfDateProblem testId={testId} />;
  }
  const traceId = isApiProblem(error) ? error.traceId : undefined;
  return (
    <Alert
      tone="danger"
      live="assertive"
      {...(title === undefined ? {} : { title })}
      {...(testId === undefined ? {} : { testId })}
    >
      <Text>{describeError(error, messages, formatKey)}</Text>
      {traceId ? (
        <Text size="sm" tone="muted">
          {messages.error.reference(traceId)}
        </Text>
      ) : null}
    </Alert>
  );
}
