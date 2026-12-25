import { TextField } from '@moderato-dev/ui-contracts/components';
import type { OwnProfileField } from '../../api/generated/identity/index.js';

interface CustomFieldsProps {
  fields: readonly OwnProfileField[];
  value: Record<string, string>;
  onChange: (value: Record<string, string>) => void;
}

/** The fields the app added in code: label, limit and required mark come from the server. */
export function CustomFields({ fields, value, onChange }: CustomFieldsProps) {
  return fields.map((custom) => (
    <TextField
      key={custom.key}
      name={`field-${custom.key}`}
      testId={`profile-${custom.key}`}
      label={custom.label}
      isRequired={custom.isRequired}
      maxLength={custom.maxLength}
      value={value[custom.key] ?? ''}
      onChange={(next) => {
        onChange({ ...value, [custom.key]: next });
      }}
    />
  ));
}
