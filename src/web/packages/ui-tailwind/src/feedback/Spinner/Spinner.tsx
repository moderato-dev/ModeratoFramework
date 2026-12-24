import type { SpinnerProps } from '@moderato-dev/ui-contracts';
import styles from '../feedback.module.css';
import { VisuallyHidden } from '../../shared/VisuallyHidden.js';
import { cx } from '../../shared/shared.js';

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
