import { Button, EmptyState } from '@moderato-dev/ui-contracts';
import { useShell } from './context.js';

export function PageNotFound() {
  const { messages } = useShell();
  return (
    <EmptyState
      title={messages.pageNotFound.title}
      description={messages.pageNotFound.body}
      action={
        <Button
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
