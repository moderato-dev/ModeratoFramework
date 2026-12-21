import {
  ToastContext,
  useUiEnvironment,
  type ToastApi,
  type ToastOptions,
} from '@moderato-dev/ui-contracts';
import { useMemo, useState, type ReactNode } from 'react';
import {
  Button as AriaButton,
  Text as AriaText,
  UNSTABLE_Toast as AriaToast,
  UNSTABLE_ToastContent as ToastContent,
  UNSTABLE_ToastQueue as ToastQueue,
  UNSTABLE_ToastRegion as ToastRegion,
} from 'react-aria-components';
import styles from '../feedback.module.css';
import { cx } from '../../shared/shared.js';

const defaultTimeout = 6000;

/**
 * React Aria toast region (landmark, F6, focus restore, pauses timers on hover/focus): provides `useToast`.
 * Uses React Aria's UNSTABLE_Toast API (React Aria 1.23).
 */
export function ToastProvider({ children }: { children: ReactNode }) {
  const { messages } = useUiEnvironment();
  const [queue] = useState(() => new ToastQueue<ToastOptions>({ maxVisibleToasts: 5 }));
  const api = useMemo<ToastApi>(
    () => ({
      show: (toast) => {
        const timeout = toast.timeout ?? defaultTimeout;
        return queue.add(toast, timeout > 0 ? { timeout: Math.max(timeout, 5000) } : {});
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
      <ToastRegion
        queue={queue}
        className={styles['toast-region']}
        aria-label={messages.toast.region}
      >
        {({ toast }) => (
          <AriaToast
            toast={toast}
            className={cx(styles.toast, styles[`alert--${toast.content.tone}`])}
          >
            <ToastContent className={styles['toast__content']}>
              <AriaText slot="title" className={styles['toast__title']}>
                {toast.content.title}
              </AriaText>
              {toast.content.description ? (
                <AriaText slot="description">{toast.content.description}</AriaText>
              ) : null}
            </ToastContent>
            <AriaButton
              slot="close"
              className={styles['toast__close']}
              aria-label={messages.toast.dismiss}
            >
              <span aria-hidden="true">×</span>
            </AriaButton>
          </AriaToast>
        )}
      </ToastRegion>
    </ToastContext>
  );
}
