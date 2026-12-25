import type { FieldBaseProps } from '@moderato-dev/ui-contracts';
import { Button, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';

export interface SecretSettingFieldProps extends FieldBaseProps {
  /** What the admin typed: `''` keeps the stored value, `null` removes it. */
  value: string | null;
  onChange: (value: string | null) => void;
  /** Whether a value is stored. The API says only this, never the value. */
  isSet: boolean;
  maxLength?: number;
}

/**
 * A secret setting: set, replace or remove it, never read it.
 * `<SecretSettingField label={…} isSet={settings.isApiKeySet} {...bindField<string | null>(field)} />`
 */
export function SecretSettingField({
  value,
  onChange,
  isSet,
  description,
  ...field
}: SecretSettingFieldProps) {
  const text = useShell().messages.settings;
  const isRemoved = isSet && value === null;
  const state = isSet ? text.secretSet : text.secretNotSet;
  return (
    <Stack gap="sm" align="start">
      <TextField
        {...field}
        type="password"
        autoComplete="new-password"
        value={value ?? ''}
        onChange={onChange}
        description={[description, isRemoved ? text.secretRemoved : state]
          .filter(Boolean)
          .join(' ')}
      />
      {isSet && !field.isReadOnly && !field.isDisabled ? (
        <Button
          size="sm"
          onPress={() => {
            onChange(isRemoved ? '' : null);
          }}
          {...(field.testId ? { testId: `${field.testId}-remove` } : {})}
        >
          {isRemoved ? text.keepSecret : text.removeSecret}
        </Button>
      ) : null}
    </Stack>
  );
}
