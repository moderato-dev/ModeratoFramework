import type { AlertProps } from '@moderato-dev/ui-contracts';
import { Alert, Button } from '@moderato-dev/ui-contracts/components';
import { useShell } from './context.js';

/** A message with the app's refresh action (`refreshApp`, ADR-0046): the user decides when, nothing refreshes by itself. */
export function RefreshAlert({
  testId = 'problem',
  ...alert
}: Pick<AlertProps, 'tone' | 'title' | 'live' | 'scrollIntoViewFor' | 'children'> & {
  testId?: string | undefined;
}) {
  const { messages, refreshApp } = useShell();
  return (
    <Alert
      {...alert}
      testId={testId}
      actions={
        <Button testId={`${testId}-refresh`} onPress={refreshApp}>
          {messages.newVersion.refresh}
        </Button>
      }
    />
  );
}
