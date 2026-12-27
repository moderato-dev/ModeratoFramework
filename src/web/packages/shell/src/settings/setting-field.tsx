import { Checkbox, RadioGroup, Select, Switch } from '@moderato-dev/ui-contracts/components';
import type { ComponentType } from 'react';
import { FormField, type FieldName, type FormFieldProps } from '../schema-form/form-field.js';
import type { SettingsFormApi } from './settings-form.js';
import { useSettingChoice, useSettingField } from './use-setting-field.js';

type ExplainedProps = 'description' | 'isReadOnly' | 'isDisabled';

export type SettingFieldProps<TValues, TProps, TOrigin extends string> = Omit<
  FormFieldProps<TValues, TProps>,
  'of' | 'name' | ExplainedProps
> & {
  /** The form that `SettingsForm` gives. */
  of: SettingsFormApi<TValues, TOrigin>;
  as: ComponentType<TProps>;
  /** A field whose origin the `SettingsForm` got. */
  name: FieldName<TValues, TProps> & TOrigin;
  help?: string;
};

// HTML has no read-only checkbox or list: a locked one is disabled.
const isChoice = (component: unknown) =>
  [Checkbox, RadioGroup, Select, Switch].some((choice) => choice === component);

/** A `FormField` that also says who set the value, and cannot be changed when that one locked it. */
export function SettingField<TValues, TProps, TOrigin extends string>(
  props: SettingFieldProps<TValues, TProps, TOrigin>,
) {
  const field = useSettingField();
  const choice = useSettingChoice();
  const { help, ...rest } = props;
  const explain = isChoice(props.as) ? choice : field;
  const fieldProps = { ...rest, ...explain(props.of.origins[props.name], help) };
  return <FormField {...(fieldProps as unknown as FormFieldProps<TValues, TProps>)} />;
}
