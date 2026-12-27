import { Form, Stack } from '@moderato-dev/ui-contracts/components';
import type { ReactNode } from 'react';
import { FormErrorSummary } from '../form-error-summary.js';
import { FormProblem } from '../form-problem.js';
import type { SchemaFormApi } from './use-schema-form.js';

export interface SchemaFormProps<TValues> {
  /** The form of `useSchemaForm`. */
  of: SchemaFormApi<TValues>;
  /** Accessible name of the form. */
  title: string;
  /** Title of the list of wrong fields after a refused submit; without it no list (a form of one field). */
  problemsTitle?: string;
  /** Prefix: the failed save is `<testId>-problem`. */
  testId?: string;
  /** Of the list of wrong fields. Default `error-summary`. */
  summaryTestId?: string;
  /** The fields and a `Button` with `type="submit"`, below each other. */
  children: ReactNode;
}

/** The form element of `useSchemaForm`: submit, the failed save and the wrong fields. */
export function SchemaForm<TValues>({
  of: { api, error },
  title,
  problemsTitle,
  testId,
  summaryTestId,
  children,
}: SchemaFormProps<TValues>) {
  return (
    <Form
      aria-label={title}
      onSubmit={() => void api.handleSubmit()}
      summary={
        <>
          <FormProblem error={error} {...(testId ? { testId: `${testId}-problem` } : {})} />
          {problemsTitle === undefined ? null : (
            <FormErrorSummary
              form={api}
              title={problemsTitle}
              {...(summaryTestId ? { testId: summaryTestId } : {})}
            />
          )}
        </>
      }
    >
      <Stack gap="md">{children}</Stack>
    </Form>
  );
}
