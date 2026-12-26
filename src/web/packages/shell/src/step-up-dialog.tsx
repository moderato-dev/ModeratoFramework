import { Button, Dialog, Text } from '@moderato-dev/ui-contracts/components';
import { useSyncExternalStore } from 'react';
import { useShell } from './context.js';

/**
 * Shown over the page when the API asks for a stronger or more recent sign-in (ADR-0047). The page stays; after the
 * sign-in in the new tab the user presses the button of the action again.
 */
export function StepUpDialog() {
  const { session, messages } = useShell();
  const { stepUp } = session;
  const question = useSyncExternalStore(stepUp.subscribe, stepUp.question);
  const text = messages.stepUp;
  if (!question) {
    return null;
  }
  return (
    <Dialog
      testId="step-up"
      isOpen
      onOpenChange={stepUp.close}
      title={text.title}
      actions={
        <>
          <Button variant="secondary" testId="step-up-cancel" onPress={stepUp.close}>
            {text.cancel}
          </Button>
          <Button testId="step-up-sign-in" onPress={stepUp.signIn}>
            {text.signIn}
          </Button>
        </>
      }
    >
      <Text>{question.reason ?? text.reason}</Text>
      <Text>{text.body}</Text>
    </Dialog>
  );
}
