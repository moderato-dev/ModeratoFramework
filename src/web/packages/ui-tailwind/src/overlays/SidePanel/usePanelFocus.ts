import { useEffect, useRef, type RefObject } from 'react';

/** Moves the focus into a panel the user opens; back to the opener, else to `main`, when closing removed the focus. */
export function usePanelFocus(isOpen: boolean): {
  panelRef: RefObject<HTMLElement | null>;
  mainRef: RefObject<HTMLDivElement | null>;
} {
  const panelRef = useRef<HTMLElement>(null);
  const mainRef = useRef<HTMLDivElement>(null);
  const opener = useRef<Element>(null);
  const wasOpen = useRef(isOpen);
  useEffect(() => {
    if (isOpen === wasOpen.current) {
      return;
    }
    wasOpen.current = isOpen;
    const { activeElement, body } = document;
    if (isOpen) {
      opener.current = activeElement;
      panelRef.current?.focus();
      return;
    }
    if (activeElement === null || activeElement === body) {
      const target = opener.current?.isConnected ? opener.current : mainRef.current;
      (target as HTMLElement | null)?.focus();
    }
    opener.current = null;
  }, [isOpen]);
  return { panelRef, mainRef };
}
