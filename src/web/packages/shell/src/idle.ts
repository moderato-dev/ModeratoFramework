import { useEffect, useRef } from 'react';

const activityEvents = ['pointerdown', 'keydown', 'wheel', 'touchstart'] as const;
const storageKey = 'moderato.lastActivity';

export interface IdleTimeoutOptions {
  /** Milliseconds without activity; `0` disables. */
  timeoutMs: number;
  onIdle: () => void;
}

/**
 * Calls `onIdle` after `timeoutMs` without user activity in any tab of the app
 * (activity is shared through `localStorage`, so a busy tab keeps the others signed in).
 */
export function useIdleTimeout({ timeoutMs, onIdle }: IdleTimeoutOptions): void {
  const onIdleRef = useRef(onIdle);
  useEffect(() => {
    onIdleRef.current = onIdle;
  }, [onIdle]);

  useEffect(() => {
    if (timeoutMs <= 0) {
      return;
    }
    let timer: ReturnType<typeof setTimeout>;
    let lastShared = 0;
    const restart = () => {
      clearTimeout(timer);
      timer = setTimeout(() => {
        onIdleRef.current();
      }, timeoutMs);
    };
    const onActivity = () => {
      restart();
      const now = Date.now();
      if (now - lastShared > 5000) {
        lastShared = now;
        try {
          localStorage.setItem(storageKey, String(now));
        } catch {
          // Storage can be unavailable (private mode, quota): idle detection stays per tab.
        }
      }
    };
    const onStorage = (event: StorageEvent) => {
      if (event.key === storageKey) {
        restart();
      }
    };
    restart();
    for (const name of activityEvents) {
      window.addEventListener(name, onActivity, { passive: true, capture: true });
    }
    window.addEventListener('storage', onStorage);
    return () => {
      clearTimeout(timer);
      for (const name of activityEvents) {
        window.removeEventListener(name, onActivity, { capture: true });
      }
      window.removeEventListener('storage', onStorage);
    };
  }, [timeoutMs]);
}
