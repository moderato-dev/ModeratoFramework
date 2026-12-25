import { ToastContext, type ToastApi, type ToastOptions } from '@moderato-dev/ui-contracts';
import { lazy, Suspense, useMemo, useState, type ReactNode } from 'react';
import { UNSTABLE_ToastQueue as ToastQueue } from 'react-aria-components';

const minToastMs = 5000;

// Loaded right after the first render: it is too large for the first load. The queue keeps a toast that comes earlier.
const Toasts = lazy(async () => ({ default: (await import('./Toasts.js')).Toasts }));

const defaultTimeout = 6000;

/** Provides `useToast`. Uses React Aria's UNSTABLE_Toast API (React Aria 1.23). */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [queue] = useState(() => new ToastQueue<ToastOptions>({ maxVisibleToasts: 5 }));
  const api = useMemo<ToastApi>(
    () => ({
      show: (toast) => {
        const timeout = toast.timeout ?? defaultTimeout;
        return queue.add(toast, timeout > 0 ? { timeout: Math.max(timeout, minToastMs) } : {});
      },
      dismiss: (id) => {
        queue.close(id);
      },
    }),
    [queue],
  );
  return (
    <ToastContext value={api}>
      {children}
      <Suspense>
        <Toasts queue={queue} />
      </Suspense>
    </ToastContext>
  );
}
