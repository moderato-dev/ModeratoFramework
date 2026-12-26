import type { ErrorSummaryItem } from '@moderato-dev/ui-contracts';
import {
  revalidateLogic,
  type AnyFieldApi,
  type AnyFormApi,
  type StandardSchemaV1,
  type ValidationLogicFn,
  type ValidationLogicProps,
} from '@tanstack/react-form';

import type { $ZodType } from 'zod/v4/core';
import { afterPress } from './after-press.js';
import type { ServerFieldErrors } from './use-field-errors.js';

/** When `schemaValidation` checks before the first submit: on leaving a field (default) or on submit only. */
export interface SchemaValidationOptions {
  mode?: 'blur' | 'submit';
}

/**
 * `useForm` options that validate the whole form with `schema`: on leaving a field (`mode`), every field on submit,
 * then on every change. Spread it: `useForm({ defaultValues, ...schemaValidation(schema), onSubmit })`.
 */
export function schemaValidation<TSchema extends StandardSchemaV1>(
  schema: TSchema,
  { mode = 'blur' }: SchemaValidationOptions = {},
) {
  return {
    validationLogic: withoutOldErrorsOnSubmit(
      revalidateLogic({ mode, modeAfterSubmission: 'change' }),
    ),
    // TanStack refuses the first submit on the errors of the last check, without checking the values of now.
    canSubmitWhenInvalid: true,
    validators: { onDynamic: schema },
  };
}

// TanStack stops a submit on a field's old error before it runs the schema, and clears it only on a field with validators.
function withoutOldErrorsOnSubmit(
  logic: (props: ValidationLogicProps) => unknown,
): ValidationLogicFn {
  return (props) =>
    logic(
      props.event.type === 'submit' && !props.validators
        ? { ...props, validators: { onDynamic: undefined } }
        : props,
    );
}

/** What a field contract shows from its schema: `isRequired` and `maxLength` (no literals in JSX). */
export interface FieldConstraints {
  isRequired: boolean;
  maxLength?: number;
}

const emptyValues: readonly unknown[] = [undefined, null, '', false];

/** Required = the schema accepts no empty value (`undefined`, `null`, `''`, `false`); `maxLength` from its checks. */
export function fieldConstraints(schema: $ZodType): FieldConstraints {
  const standard = (schema as unknown as StandardSchemaV1)['~standard'];
  const isRequired = emptyValues.every((value) => {
    const result = standard.validate(value);
    return !(result instanceof Promise) && result.issues !== undefined;
  });
  const maxLength = maxLengthOf(schema);
  return maxLength === undefined ? { isRequired } : { isRequired, maxLength };
}

function maxLengthOf(schema: $ZodType): number | undefined {
  const def = schema._zod.def as {
    innerType?: $ZodType;
    checks?: { _zod: { def: { check: string; maximum?: number; length?: number } } }[];
  };
  const limits = (def.checks ?? []).flatMap(({ _zod: { def: check } }) => {
    if (check.check === 'max_length') {
      return [check.maximum ?? Infinity];
    }
    return check.check === 'length_equals' ? [check.length ?? Infinity] : [];
  });
  if (limits.length > 0) {
    return Math.min(...limits);
  }
  return def.innerType ? maxLengthOf(def.innerType) : undefined;
}

// A field's errors: strings (custom validators) or Standard Schema issues, possibly in arrays.
function messageOf(error: unknown): string | undefined {
  if (typeof error === 'string') {
    return error === '' ? undefined : error;
  }
  if (Array.isArray(error)) {
    return firstMessage(error);
  }
  if (typeof error === 'object' && error !== null && 'message' in error) {
    return messageOf(error.message);
  }
  return undefined;
}

function firstMessage(errors: readonly unknown[]): string | undefined {
  for (const error of errors) {
    const message = messageOf(error);
    if (message !== undefined) {
      return message;
    }
  }
  return undefined;
}

const isShown = (form: AnyFormApi, meta: { isTouched: boolean }): boolean =>
  meta.isTouched || (form.state as { submissionAttempts: number }).submissionAttempts > 0;

/** The error to show: after the field was left, or after a submit attempt. */
export function fieldError(field: AnyFieldApi): string | undefined {
  const { meta } = field.state;
  return isShown(field.form, meta) ? firstMessage(meta.errors) : undefined;
}

/**
 * Props for a value field contract (`TextField`, `Select`, `NumberField`, `DateField`, …). `serverErrors` =
 * `useFieldErrors(save.error)`: what the server says about this field stays there until the next save.
 */
export function bindField<T>(field: AnyFieldApi, serverErrors?: ServerFieldErrors) {
  return {
    name: field.name as string,
    value: field.state.value as T,
    onChange: (value: T) => {
      field.handleChange(value);
    },
    onBlur: () => {
      afterPress(() => {
        field.handleBlur();
      });
    },
    error: fieldError(field) ?? serverErrors?.[field.name as string],
  };
}

/** Props for `Checkbox` and `Switch`. */
export function bindCheckbox(field: AnyFieldApi, serverErrors?: ServerFieldErrors) {
  const { value, onChange, ...rest } = bindField<boolean>(field, serverErrors);
  return { ...rest, isSelected: value, onChange };
}

/** What the error summary lists, in field order: the errors shown on the fields. */
export function errorSummaryOf(form: AnyFormApi): ErrorSummaryItem[] {
  const meta = form.state.fieldMeta as Record<
    string,
    { errors: readonly unknown[]; isTouched: boolean } | undefined
  >;
  return Object.entries(meta).flatMap(([name, m]) => {
    const message = m && isShown(form, m) ? firstMessage(m.errors) : undefined;
    return message ? [{ name, message }] : [];
  });
}

/** Save only when something changed and nothing is being saved. */
export function canSave(form: AnyFormApi): boolean {
  const state = form.state as { isDefaultValue: boolean; isSubmitting: boolean };
  return !state.isDefaultValue && !state.isSubmitting;
}
