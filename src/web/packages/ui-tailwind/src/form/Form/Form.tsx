import type { FormProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import styles from '../form.module.css';
import { FormIdContext } from '../../shared/shared.js';

/** `<form noValidate>`: native constraint attributes stay for assistive technology, browser bubbles never show. */
export function Form({ onSubmit, children, summary, testId, ...aria }: FormProps) {
  const id = useId().replace(/:/g, '');
  return (
    <FormIdContext value={id}>
      <form
        id={id}
        noValidate
        className={styles.form}
        aria-label={aria['aria-label']}
        data-testid={testId}
        onSubmit={(event) => {
          event.preventDefault();
          onSubmit();
        }}
      >
        {summary}
        {children}
      </form>
    </FormIdContext>
  );
}
