import { useForm, type ReactFormExtendedApi, type StandardSchemaV1 } from '@tanstack/react-form';
import { useMemo } from 'react';
import { parse, type $ZodType, type output } from 'zod/v4/core';
import { schemaValidation, type SchemaValidationOptions } from '../form.js';
import { useFieldErrors, type ServerFieldErrors } from '../use-field-errors.js';

/** The TanStack form of `useSchemaForm`: `reset`, `handleSubmit`, `Subscribe`, and `Field` for a special field. */
export type SchemaFormStore<TValues> = ReactFormExtendedApi<
  TValues,
  undefined,
  undefined,
  undefined,
  undefined,
  undefined,
  undefined,
  undefined,
  StandardSchemaV1<TValues, unknown>,
  undefined,
  undefined,
  unknown
>;

/** What `useSchemaForm` gives: pass it as `of` to `SchemaForm` and `FormField`. */
export interface SchemaFormApi<TValues> {
  api: SchemaFormStore<TValues>;
  schema: $ZodType;
  /** The failed save. */
  error: unknown;
  /** What the server said about each field; for `bindField` of a special field. */
  serverErrors: ServerFieldErrors;
}

export interface SchemaFormOptions<
  TValues,
  TSchema extends $ZodType<unknown, TValues>,
> extends SchemaValidationOptions {
  schema: TSchema;
  defaultValues: TValues;
  /** `save.error`: above the form and at the fields it names. */
  error: unknown;
  /** Gets the values as the schema returns them (trimmed, typed), only when they are valid. */
  onSubmit: (values: output<TSchema>) => void;
}

/** A form with one schema: checks, messages, required marks and server errors need nothing per field. */
export function useSchemaForm<TValues, TSchema extends $ZodType<unknown, TValues>>({
  schema,
  defaultValues,
  error,
  mode = 'blur',
  onSubmit,
}: SchemaFormOptions<TValues, TSchema>): SchemaFormApi<TValues> {
  const serverErrors = useFieldErrors(error);
  const api: SchemaFormStore<TValues> = useForm({
    defaultValues,
    ...schemaValidation(schema as unknown as StandardSchemaV1<TValues, unknown>, { mode }),
    onSubmit: ({ value }) => {
      onSubmit(parse(schema, value));
    },
  });
  return useMemo(() => ({ api, schema, error, serverErrors }), [api, schema, error, serverErrors]);
}
