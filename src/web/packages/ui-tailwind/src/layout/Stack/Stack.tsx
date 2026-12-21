import type { StackProps } from '@moderato-dev/ui-contracts';
import styles from '../layout.module.css';
import { cx } from '../../shared/shared.js';

export function Stack({
  children,
  direction = 'column',
  gap = 'md',
  align,
  justify,
  wrap,
  testId,
}: StackProps) {
  return (
    <div
      className={cx(
        styles.stack,
        direction === 'row' && styles['stack--row'],
        wrap && styles['stack--wrap'],
        styles[`gap--${gap}`],
        align && styles[`align--${align}`],
        justify && styles[`justify--${justify}`],
      )}
      data-testid={testId}
    >
      {children}
    </div>
  );
}
