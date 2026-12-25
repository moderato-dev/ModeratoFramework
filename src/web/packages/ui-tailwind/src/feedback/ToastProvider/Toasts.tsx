import { useUiEnvironment, type ToastOptions } from '@moderato-dev/ui-contracts';
import {
  Button as AriaButton,
  Text as AriaText,
  UNSTABLE_Toast as AriaToast,
  UNSTABLE_ToastContent as ToastContent,
  UNSTABLE_ToastRegion as ToastRegion,
  type UNSTABLE_ToastQueue as ToastQueue,
} from 'react-aria-components';
import styles from '../feedback.module.css';
import { cx } from '../../shared/shared.js';

/** React Aria toast region: landmark, F6, focus restore, pauses timers on hover/focus. */
export function Toasts({ queue }: { queue: ToastQueue<ToastOptions> }) {
  const { messages } = useUiEnvironment();
  return (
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
  );
}
