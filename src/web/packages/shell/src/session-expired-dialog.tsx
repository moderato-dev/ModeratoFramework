import { Button, Dialog, Text } from '@moderato-dev/ui-contracts/components';
import { useSyncExternalStore } from 'react';
import { useShell } from './context.js';

/**
 * Shown over the page when the session is gone (an API 401, another tab signed out, a check on return to the tab).
 * The page stays, so a form keeps its input; "Sign in" opens the login in a new tab that closes itself and tells this one (ADR-0047).
 */
export function SessionExpiredDialog() {
  const { session, messages } = useShell();
  const expired = useSyncExternalStore(session.subscribe, session.isExpired);
  const text = messages.sessionExpired;
  if (!expired) {
    return null;
  }
  return (
    <Dialog
      testId="session-expired"
      isOpen
      onOpenChange={() => undefined}
      isDismissable={false}
      role="alertdialog"
      title={text.title}
      actions={
        <Button testId="session-expired-sign-in" onPress={session.signIn}>
          {text.signIn}
        </Button>
      }
    >
      <Text>{text.body}</Text>
    </Dialog>
  );
}
