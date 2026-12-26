import type { ProgressProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import styles from '../feedback.module.css';

const percentMax = 100;

/** Native `<progress>` with its `<label>`; indeterminate without `value`. */
export function Progress({ label, value, max = percentMax, testId }: ProgressProps) {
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
