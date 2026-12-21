import type { BadgeProps } from '@moderato-dev/ui-contracts';
import styles from '../feedback.module.css';
import { cx } from '../../shared/shared.js';

export function Badge({ tone = 'neutral', children, testId }: BadgeProps) {
  return (
    <span className={cx(styles.badge, styles[`badge--${tone}`])} data-testid={testId}>
      {children}
    </span>
  );
}
