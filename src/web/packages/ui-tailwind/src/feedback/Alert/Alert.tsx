import type { AlertProps } from '@moderato-dev/ui-contracts';
import styles from '../feedback.module.css';
import { cx } from '../../shared/shared.js';

/** `role="alert"` (assertive) or `role="status"` (polite); `off` for static notices. */
export function Alert({ tone, title, children, actions, live, testId }: AlertProps) {
  const politeness = live ?? (tone === 'danger' || tone === 'warning' ? 'assertive' : 'polite');
  const role =
    politeness === 'assertive' ? 'alert' : politeness === 'polite' ? 'status' : undefined;
  return (
    <div role={role} className={cx(styles.alert, styles[`alert--${tone}`])} data-testid={testId}>
      {title ? <p className={styles['alert__title']}>{title}</p> : null}
      <div>{children}</div>
      {actions ? <div className={styles['alert__actions']}>{actions}</div> : null}
    </div>
  );
}
