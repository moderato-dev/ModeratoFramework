import { ApiProblem } from '@moderato-dev/api';
import { Text } from '@moderato-dev/ui-contracts/components';
import { useEffect, useState } from 'react';
import { useShell } from './context.js';
import { ProblemAlert } from './problem-alert.js';
import { RefreshAlert } from './refresh-alert.js';

/** A page whose file did not load: a server that answers means a deploy replaced it, else it is the connection. */
export function PageFileProblem({ onRetry }: { onRetry?: (() => void) | undefined }) {
  const { messages, version } = useShell();
  const [isServerReachable, setIsServerReachable] = useState<boolean>();
  useEffect(() => {
    let isCurrent = true;
    void version.check().then((answered) => {
      if (isCurrent) {
        setIsServerReachable(answered);
      }
    });
    return () => {
      isCurrent = false;
    };
  }, [version]);
  if (isServerReachable === undefined) {
    return <Text>{messages.loading}</Text>;
  }
  return isServerReachable ? (
    <RefreshAlert tone="info" live="assertive" title={messages.newVersion.title}>
      {messages.newVersion.missingPage}
    </RefreshAlert>
  ) : (
    <ProblemAlert error={ApiProblem.network(undefined)} onRetry={onRetry} />
  );
}
