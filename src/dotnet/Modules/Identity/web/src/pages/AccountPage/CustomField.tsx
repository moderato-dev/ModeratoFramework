import { bindField, type ServerFieldErrors } from '@moderato-dev/shell';
import { TextField } from '@moderato-dev/ui-contracts/components';
import type { AnyFieldApi } from '@tanstack/react-form';
import type { OwnProfileField } from '../../api/generated/identity/index.js';

interface CustomFieldProps {
  custom: OwnProfileField;
  field: AnyFieldApi;
  serverErrors: ServerFieldErrors;
}

/** A field the app added in code: label, limit and required mark come from the server. */
export function CustomField({ custom, field, serverErrors }: CustomFieldProps) {
  return (
    <TextField
      testId={`profile-${custom.key}`}
      label={custom.label}
      isRequired={custom.isRequired}
      maxLength={custom.maxLength}
      {...bindField<string>(field, serverErrors)}
    />
  );
}
