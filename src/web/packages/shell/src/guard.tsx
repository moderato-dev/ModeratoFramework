import { Button, Dialog, Text } from '@moderato-dev/ui-contracts/components';
import type { AnyFormApi } from '@tanstack/react-form';
import { useBlocker } from '@tanstack/react-router';
import { useShell } from './context.js';
import { canSave } from './form.js';

export type UnsavedChangesGuardProps =
  /** A TanStack form: guarded while it differs from its original values (the same test as `canSave`). */
  | { form: AnyFormApi; when?: never }
  /** Any other unsaved state. */
  | { when: boolean; form?: never };

/**
 * While there are unsaved changes, leaving the page asks for confirmation: in-app navigation shows a dialog,
 * closing or reloading the tab the browser's own prompt. A search change on the same page is not leaving.
 */
export function UnsavedChangesGuard({ form, when }: UnsavedChangesGuardProps) {
  // Read when navigation starts, so a form needs no re-render to be guarded. Unsaved = what `canSave` allows to save
  // (differs from its original values, not submitting), so a submit that navigates is not blocked.
  const hasUnsavedChanges = () => (form ? canSave(form) : when);
  const { messages } = useShell();
  const blocker = useBlocker({
    // A search change on the same page (tab, filter) keeps the form on screen.
    shouldBlockFn: ({ current, next }) => current.pathname !== next.pathname && hasUnsavedChanges(),
    enableBeforeUnload: hasUnsavedChanges,
    withResolver: true,
  });
  const text = messages.unsavedChanges;
  return (
    <Dialog
      testId="unsaved-changes"
      isOpen={blocker.status === 'blocked'}
      onOpenChange={(open) => {
        if (!open) {
          blocker.reset?.();
        }
      }}
      role="alertdialog"
      title={text.title}
      actions={
        <>
          <Button testId="unsaved-changes-stay" onPress={() => blocker.reset?.()}>
            {text.stay}
          </Button>
          <Button
            testId="unsaved-changes-leave"
            variant="danger"
            onPress={() => blocker.proceed?.()}
          >
            {text.leave}
          </Button>
        </>
      }
    >
      <Text>{text.body}</Text>
    </Dialog>
  );
}
