import type { AlertProps } from '@moderato-dev/ui-contracts';
import { useEffect, useRef } from 'react';
import styles from '../feedback.module.css';
import { cx } from '../../shared/shared.js';

/** `role="alert"` (assertive) or `role="status"` (polite); `off` for static notices. */
export function Alert({
  tone,
  title,
  children,
  actions,
  live,
  scrollIntoViewFor,
  testId,
}: AlertProps) {
  const ref = useRef<HTMLDivElement>(null);
  useEffect(() => {
    // jsdom, the DOM of the apps' tests, has no scrollIntoView.
    if (scrollIntoViewFor !== undefined && ref.current && 'scrollIntoView' in ref.current) {
      ref.current.scrollIntoView({ block: 'nearest' });
    }
  }, [scrollIntoViewFor]);
  const politeness = live ?? (tone === 'danger' || tone === 'warning' ? 'assertive' : 'polite');
  const role =
    politeness === 'assertive' ? 'alert' : politeness === 'polite' ? 'status' : undefined;
  return (
    <div
      ref={ref}
      role={role}
      className={cx(styles.alert, styles[`alert--${tone}`])}
      data-testid={testId}
    >
      {title ? <p className={styles['alert__title']}>{title}</p> : null}
      <div>{children}</div>
      {actions ? <div className={styles['alert__actions']}>{actions}</div> : null}
    </div>
  );
}
