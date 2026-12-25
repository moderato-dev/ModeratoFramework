import { bindField } from '@moderato-dev/shell';
import { TextField } from '@moderato-dev/ui-contracts/components';
import type { AnyFieldApi } from '@tanstack/react-form';
import type { OwnProfileField } from '../../api/generated/identity/index.js';

interface CustomFieldProps {
  custom: OwnProfileField;
  field: AnyFieldApi;
  /** The failed save: the server checks the fields too. */
  problem: unknown;
}

/** A field the app added in code: label, limit and required mark come from the server. */
export function CustomField({ custom, field, problem }: CustomFieldProps) {
  return (
    <TextField
      testId={`profile-${custom.key}`}
      label={custom.label}
      isRequired={custom.isRequired}
      maxLength={custom.maxLength}
      {...bindField<string>(field, problem)}
    />
  );
}
