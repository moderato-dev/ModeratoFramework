import { Button, EmptyState } from '@moderato-dev/ui-contracts/components';
import { useLayoutEffect, useRef, type CSSProperties } from 'react';
import { useShell } from './context.js';
import { useAuth } from './use-auth.js';

const cover: CSSProperties = {
  boxSizing: 'border-box',
  position: 'fixed',
  inset: 0,
  width: '100vw',
  height: '100dvh',
  maxWidth: 'none',
  maxHeight: 'none',
  margin: 0,
  border: 0,
  background: 'Canvas',
  color: 'CanvasText',
};

/** Covers the page after the lock time. The page stays behind it, with its unsaved work; signing in uncovers it. */
export function LockScreen() {
  const { session, messages } = useShell();
  const { logout } = useAuth();
  const ref = useRef<HTMLDialogElement>(null);
  const text = messages.screenLock;
  // Before the browser paints: nothing of the page shows after a reload.
  useLayoutEffect(() => {
    const dialog = ref.current;
    dialog?.showModal();
    return () => {
      dialog?.close();
    };
  }, []);
  return (
    <dialog
      ref={ref}
      style={cover}
      aria-modal="true"
      aria-label={text.title}
      data-testid="screen-lock"
      data-react-aria-top-layer="true"
      onCancel={(event) => {
        event.preventDefault();
      }}
      onClose={(event) => {
        // A browser lets a second Escape through.
        if (event.currentTarget.isConnected && !event.currentTarget.open) {
          event.currentTarget.showModal();
        }
      }}
    >
      <EmptyState
        testId="screen-lock-text"
        title={text.title}
        description={text.body}
        action={
          <>
            <Button testId="screen-lock-sign-in" onPress={session.unlock}>
              {text.signIn}
            </Button>
            <Button testId="screen-lock-sign-out" variant="secondary" onPress={logout}>
              {text.signOut}
            </Button>
          </>
        }
      />
    </dialog>
  );
}
