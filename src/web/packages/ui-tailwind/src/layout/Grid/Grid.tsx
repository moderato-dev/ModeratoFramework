import type { GridProps } from '@moderato-dev/ui-contracts';
import styles from '../layout.module.css';
import { cx } from '../../shared/shared.js';

export function Grid({ children, minColumnWidth = 'md', gap = 'md', testId }: GridProps) {
  return (
    <div
      className={cx(styles.grid, styles[`grid--${minColumnWidth}`], styles[`gap--${gap}`])}
      data-testid={testId}
    >
      {children}
    </div>
  );
}
