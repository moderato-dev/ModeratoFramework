import { isApiProblem } from '@moderato-dev/api';
import { useMessageKeyFormatter } from '@moderato-dev/i18n';
import { Alert, Button, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from './context.js';
import { describeError } from './messages.js';

/** Shows an error as an alert with the backend's trace id and, when it can help, a retry. */
export function ProblemView({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  const { messages } = useShell();
  const formatKey = useMessageKeyFormatter();
  const traceId = isApiProblem(error) ? error.traceId : undefined;
  const canRetry =
    onRetry && (!isApiProblem(error) || error.kind === 'network' || error.kind === 'server');
  return (
    <Alert
      testId="problem"
      tone="danger"
      title={messages.error.title}
      actions={
        canRetry ? (
          <Button testId="problem-retry" onPress={onRetry}>
            {messages.error.retry}
          </Button>
        ) : undefined
      }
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
