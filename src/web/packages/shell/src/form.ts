import { isApiProblem } from '@moderato-dev/api';
import type { ErrorSummaryItem } from '@moderato-dev/ui-contracts';
import type { AnyFieldApi, AnyFormApi } from '@tanstack/react-form';

/**
 * Glue between TanStack Form and the UI contracts. Forms use `noValidate`: native attributes
 * (`required`, `maxLength`) stay for assistive technology, the messages come from these rules and the
 * server, shown inline and in the error summary.
 */
export const rules = {
  required:
    (message: string) =>
    ({ value }: { value: unknown }) =>
      value === undefined ||
      value === null ||
      (typeof value === 'string' && value.trim() === '') ||
      value === false
        ? message
        : undefined,
  maxLength:
    (max: number, message: string) =>
    ({ value }: { value: unknown }) =>
      typeof value === 'string' && value.length > max ? message : undefined,
  pattern:
    (pattern: RegExp, message: string) =>
    ({ value }: { value: unknown }) =>
      typeof value === 'string' && value !== '' && !pattern.test(value) ? message : undefined,
};

const firstMessage = (errors: readonly unknown[]): string | undefined =>
  errors.find((e): e is string => typeof e === 'string' && e !== '');

/** The error to show: after the field was left, or after a submit attempt. */
export function fieldError(field: AnyFieldApi): string | undefined {
  const { meta } = field.state;
  const attempted = (field.form.state as { submissionAttempts: number }).submissionAttempts > 0;
  return meta.isTouched || attempted ? firstMessage(meta.errors) : undefined;
}

function clearServerError(field: AnyFieldApi): void {
  if (field.state.meta.errorMap.onServer === undefined) {
    return;
  }
  field.setMeta((meta) => ({ ...meta, errorMap: { ...meta.errorMap, onServer: undefined } }));
}

/** Props for a value field contract (`TextField`, `Select`, `NumberField`, `DateField`, …). */
export function bindField<T>(field: AnyFieldApi) {
  return {
    name: field.name as string,
    value: field.state.value as T,
    onChange: (value: T) => {
      clearServerError(field);
      field.handleChange(value);
    },
    onBlur: () => {
      field.handleBlur();
    },
    error: fieldError(field),
  };
}

/** Props for `Checkbox` and `Switch`. */
export function bindCheckbox(field: AnyFieldApi) {
  const { value, onChange, ...rest } = bindField<boolean>(field);
  return { ...rest, isSelected: value, onChange };
}

/** Everything the error summary lists, in field order. */
export function errorSummaryOf(form: AnyFormApi): ErrorSummaryItem[] {
  const meta = form.state.fieldMeta as Record<string, { errors: readonly unknown[] } | undefined>;
  return Object.entries(meta).flatMap(([name, m]) => {
    const message = m ? firstMessage(m.errors) : undefined;
    return message ? [{ name, message }] : [];
  });
}

/** Save only when something changed and nothing is being saved. */
export function canSave(form: AnyFormApi): boolean {
  const state = form.state as { isDefaultValue: boolean; isSubmitting: boolean };
  return !state.isDefaultValue && !state.isSubmitting;
}

/**
 * Puts a 400's field errors on the matching fields on screen (shown until the user edits that field).
 * Returns the messages that match no field on screen, for an alert or a toast.
 */
export function applyServerErrors(form: AnyFormApi, error: unknown): string[] {
  if (!isApiProblem(error) || error.kind !== 'validation') {
    return [];
  }
  const onScreen = new Set(Object.keys(form.state.fieldMeta as object));
  const unmatched: string[] = [];
  for (const [name, message] of Object.entries(error.fieldErrors)) {
    if (!onScreen.has(name)) {
      unmatched.push(message);
      continue;
    }
    form.setFieldMeta(name, (meta) => ({
      ...meta,
      isTouched: true,
      errorMap: { ...meta.errorMap, onServer: message },
    }));
  }
  return unmatched;
}
