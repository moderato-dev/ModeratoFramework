import { useRef, type PointerEvent } from 'react';

/** React Aria selects on mouse down, before the click moves the focus: a panel opened then would lose it again. */
export function useAfterMousePress() {
  const isPressing = useRef(false);
  return {
    onPointerDownCapture: ({ pointerType }: PointerEvent): void => {
      isPressing.current = pointerType === 'mouse';
      onRelease(() => {
        isPressing.current = false;
      });
    },
    /** Runs the action when the mouse button is up again; at once when it is not down. */
    afterPress: (action: () => void): void => {
      if (isPressing.current) {
        onRelease(action);
        return;
      }
      action();
    },
  };
}

function onRelease(action: () => void): void {
  const release = new AbortController();
  for (const event of ['pointerup', 'pointercancel']) {
    window.addEventListener(
      event,
      () => {
        release.abort();
        action();
      },
      { signal: release.signal },
    );
  }
}
