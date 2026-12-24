import type { TextProps } from '@moderato-dev/ui-contracts';
import styles from '../layout.module.css';
import { cx } from '../../shared/shared.js';

export function Text({
  children,
  tone = 'default',
  size = 'md',
  weight = 'regular',
  testId,
}: TextProps) {
  return (
    <p
      className={cx(
        styles.text,
        tone !== 'default' && styles[`text--${tone}`],
        size !== 'md' && styles[`text--${size}`],
        weight === 'bold' && styles['text--bold'],
      )}
      data-testid={testId}
    >
      {children}
    </p>
  );
}
