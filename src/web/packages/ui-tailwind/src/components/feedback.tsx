import {
  ToastContext,
  useUiEnvironment,
  type AlertProps,
  type BadgeProps,
  type ProgressProps,
  type SpinnerProps,
  type ToastApi,
  type ToastOptions,
} from '@moderato-dev/ui-contracts';
import { useId, useMemo, useState, type ReactNode } from 'react';
import {
  Button as AriaButton,
  Text as AriaText,
  UNSTABLE_Toast as AriaToast,
  UNSTABLE_ToastContent as ToastContent,
  UNSTABLE_ToastQueue as ToastQueue,
  UNSTABLE_ToastRegion as ToastRegion,
} from 'react-aria-components';
import styles from './feedback.module.css';
import { cx, VisuallyHidden } from './shared.js';

/** `role="status"`: the label is announced politely. */
export function Spinner({ label, size = 'md', testId }: SpinnerProps) {
  return (
    <span
      role="status"
      className={cx(styles.spinner, size !== 'md' && styles[`spinner--${size}`])}
      data-testid={testId}
    >
      <span className={styles['spinner__circle']} aria-hidden="true" />
      <VisuallyHidden>{label}</VisuallyHidden>
    </span>
  );
}

/** Native `<progress>` with its `<label>`; indeterminate without `value`. */
export function Progress({ label, value, max = 100, testId }: ProgressProps) {
  const id = useId();
  return (
    <div className={styles.progress}>
      <label htmlFor={id} className={styles['progress__label']}>
        {label}
      </label>
      <progress
        id={id}
        className={styles['progress__bar']}
        max={max}
        {...(value === undefined ? {} : { value })}
        data-testid={testId}
      />
    </div>
  );
}

/** `role="alert"` (assertive) or `role="status"` (polite); `off` for static notices. */
export function Alert({ tone, title, children, actions, live, testId }: AlertProps) {
  const politeness = live ?? (tone === 'danger' || tone === 'warning' ? 'assertive' : 'polite');
  const role = politeness === 'assertive' ? 'alert' : politeness === 'polite' ? 'status' : undefined;
  return (
    <div role={role} className={cx(styles.alert, styles[`alert--${tone}`])} data-testid={testId}>
      {title ? <p className={styles['alert__title']}>{title}</p> : null}
      <div>{children}</div>
      {actions ? <div className={styles['alert__actions']}>{actions}</div> : null}
    </div>
  );
}

export function Badge({ tone = 'neutral', children, testId }: BadgeProps) {
  return (
    <span className={cx(styles.badge, styles[`badge--${tone}`])} data-testid={testId}>
      {children}
    </span>
  );
}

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
      <ToastRegion queue={queue} className={styles['toast-region']} aria-label={messages.toast.region}>
        {({ toast }) => (
          <AriaToast toast={toast} className={cx(styles.toast, styles[`alert--${toast.content.tone}`])}>
            <ToastContent className={styles['toast__content']}>
              <AriaText slot="title" className={styles['toast__title']}>
                {toast.content.title}
              </AriaText>
              {toast.content.description ? <AriaText slot="description">{toast.content.description}</AriaText> : null}
            </ToastContent>
            <AriaButton slot="close" className={styles['toast__close']} aria-label={messages.toast.dismiss}>
              <span aria-hidden="true">×</span>
            </AriaButton>
          </AriaToast>
        )}
      </ToastRegion>
    </ToastContext>
  );
}
