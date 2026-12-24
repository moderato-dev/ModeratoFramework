import { ErrorSummary } from '@moderato-dev/ui-contracts/components';
import { useSelector, type AnyFormApi } from '@tanstack/react-form';
import { useMemo } from 'react';
import { errorSummaryOf } from './form.js';

export interface FormErrorSummaryProps {
  /** The form of `useForm`. */
  form: AnyFormApi;
  title: string;
  /** Default `error-summary`. */
  testId?: string;
}

/** Every wrong field of the last submit, for the `summary` of a `Form`; nothing before a submit. */
export function FormErrorSummary({ form, title, testId = 'error-summary' }: FormErrorSummaryProps) {
  // The errors are complete when the attempt ends, not when it is counted.
  const attempts = useSelector(form.store, (state) => state.submissionAttempts);
  const isSubmitting = useSelector(form.store, (state) => state.isSubmitting);
  const errors = useMemo(
    () => (attempts > 0 && !isSubmitting ? errorSummaryOf(form) : []),
    [form, attempts, isSubmitting],
  );
  return <ErrorSummary title={title} errors={errors} testId={testId} />;
}
