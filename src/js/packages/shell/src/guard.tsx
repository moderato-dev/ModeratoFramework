import { Button, Dialog, Text } from '@moderato/ui-contracts';
import { useBlocker } from '@tanstack/react-router';
import { useShell } from './context.js';

/**
 * While `when` is true, leaving the page asks for confirmation: in-app navigation shows a dialog,
 * closing or reloading the tab the browser's own prompt.
 */
export function UnsavedChangesGuard({ when }: { when: boolean }) {
  const { messages } = useShell();
  const blocker = useBlocker({ shouldBlockFn: () => when, enableBeforeUnload: () => when, withResolver: true });
  const text = messages.unsavedChanges;
  return (
    <Dialog
      isOpen={blocker.status === 'blocked'}
      onOpenChange={(open) => {
        if (!open) blocker.reset?.();
      }}
      role="alertdialog"
      title={text.title}
      actions={
        <>
          <Button onPress={() => blocker.reset?.()}>{text.stay}</Button>
          <Button variant="danger" onPress={() => blocker.proceed?.()}>
            {text.leave}
          </Button>
        </>
      }
    >
      <Text>{text.body}</Text>
    </Dialog>
  );
}
