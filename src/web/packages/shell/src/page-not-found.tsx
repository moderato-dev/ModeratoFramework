import { Button, EmptyState } from '@moderato-dev/ui-contracts/components';
import { useShell } from './context.js';

export function PageNotFound() {
  const { messages } = useShell();
  return (
    <EmptyState
      testId="page-not-found"
      title={messages.pageNotFound.title}
      description={messages.pageNotFound.body}
      action={
        <Button
          testId="page-not-found-home"
          onPress={() => {
            window.location.assign('/');
          }}
        >
          {messages.pageNotFound.home}
        </Button>
      }
    />
  );
}
