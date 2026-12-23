import type { FieldProps } from '@moderato-dev/ui-contracts';
import { FieldHelp } from '../../shared/FieldHelp.js';
import { LabelText } from '../../shared/LabelText.js';
import { fieldStyles as f, useFieldIds } from '../../shared/shared.js';

/** Label, help and error wiring for a custom control (render prop receives the ARIA attributes). */
export function Field({
  name,
  label,
  description,
  error,
  isRequired,
  children,
  testId,
}: FieldProps) {
  const ids = useFieldIds(name, description, error);
  return (
    <div className={f.field} data-testid={testId}>
      <label htmlFor={ids.id} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </label>
      {children({
        id: ids.id,
        name,
        ...(ids.describedBy ? { 'aria-describedby': ids.describedBy } : {}),
        ...(error ? { 'aria-invalid': true as const } : {}),
        ...(isRequired ? { 'aria-required': true as const } : {}),
      })}
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}
