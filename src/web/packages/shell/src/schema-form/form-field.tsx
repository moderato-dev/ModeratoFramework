import type { AnyFieldApi, DeepKeysOfType } from '@tanstack/react-form';
import type { ComponentType, ReactNode } from 'react';
import { bindCheckbox, bindField, fieldConstraints } from '../form.js';
import { schemaAt } from './schema-at.js';
import type { SchemaFormApi } from './use-schema-form.js';

/** What a field component edits: `isSelected` of a `Checkbox` or `Switch`, `value` of the others. */
export type FieldValue<TProps> = TProps extends { isSelected: boolean }
  ? boolean
  : TProps extends { value: infer TValue }
    ? TValue
    : never;

/** The names in the form whose value the component can show. */
export type FieldName<TValues, TProps> = DeepKeysOfType<TValues, FieldValue<TProps>>;

type BoundProps = 'name' | 'value' | 'isSelected' | 'onChange' | 'onBlur' | 'error';

export type FormFieldProps<TValues, TProps> = Omit<TProps, BoundProps> & {
  /** The form of `useSchemaForm`. */
  of: SchemaFormApi<TValues>;
  /** The field contract, e.g. `TextField`; or an own component with the same `name`, `value`, `onChange`, `error`. */
  as: ComponentType<TProps>;
  name: FieldName<TValues, TProps>;
};

/**
 * One field of a form: `<FormField of={form} as={TextField} name="email" label={t('email')} />`. Value, error, required
 * mark and maximum length come from the form and its schema; the other props go to the component.
 */
export function FormField<TValues, TProps>({
  of: { api, schema, serverErrors },
  as,
  name,
  ...props
}: FormFieldProps<TValues, TProps>) {
  // The types of the caller are checked above; inside, the name and the props are any of them.
  const Field = api.Field as unknown as ComponentType<{
    name: string;
    children: (field: AnyFieldApi) => ReactNode;
  }>;
  const Component = as as ComponentType<object>;
  const fieldSchema = schemaAt(schema, name);
  const constraints = fieldSchema ? fieldConstraints(fieldSchema) : {};
  return (
    <Field name={name}>
      {(field) => {
        const isChoice = typeof field.state.value === 'boolean';
        const bound = (isChoice ? bindCheckbox : bindField)(field, serverErrors);
        return <Component {...constraints} {...props} {...bound} />;
      }}
    </Field>
  );
}
