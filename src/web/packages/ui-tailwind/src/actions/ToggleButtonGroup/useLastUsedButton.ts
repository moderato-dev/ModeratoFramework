import { useRef, type FocusEvent, type KeyboardEvent } from 'react';

const isFromOrToOutside = ({ currentTarget, relatedTarget }: FocusEvent): boolean =>
  !currentTarget.contains(relatedTarget);

/** React Aria forgets the button used last when Shift+Tab comes from a tree or table: those move the focus by script first. */
export function useLastUsedButton() {
  const lastUsed = useRef<Element>(null);
  return {
    onKeyDownCapture: ({ key }: KeyboardEvent): void => {
      if (key === 'Tab') {
        lastUsed.current = document.activeElement;
      }
    },
    onBlurCapture: (event: FocusEvent): void => {
      if (isFromOrToOutside(event)) {
        lastUsed.current ??= event.target;
      }
    },
    onFocusCapture: (event: FocusEvent): void => {
      if (!isFromOrToOutside(event)) {
        return;
      }
      const button = lastUsed.current as HTMLElement | null;
      lastUsed.current = null;
      button?.focus();
    },
    // A pressed button keeps the focus itself.
    onPointerDownCapture: (): void => {
      lastUsed.current = null;
    },
  };
}
