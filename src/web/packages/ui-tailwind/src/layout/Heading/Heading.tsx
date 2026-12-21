import type { HeadingProps } from '@moderato-dev/ui-contracts';
import styles from '../layout.module.css';

export function Heading({ level, children, testId }: HeadingProps) {
  const H = `h${String(level)}` as 'h1';
  return (
    <H className={styles[`heading--${String(level)}`]} data-testid={testId}>
      {children}
    </H>
  );
}
