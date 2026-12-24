import type { NumberFieldProps } from '@moderato-dev/ui-contracts';
import {
  FieldError,
  Input,
  Label,
  NumberField as AriaNumberField,
  Text as AriaText,
} from 'react-aria-components';
import { LabelText } from '../../shared/LabelText.js';
import { fieldStyles as f, useFieldIds } from '../../shared/shared.js';

/** React Aria NumberField: locale-aware parsing and formatting (`1.234,5` in nl), increment keys; a number outside the limits stays. */
export function NumberField({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  isReadOnly,
  value,
  onChange,
  onBlur,
  minValue,
  maxValue,
  step,
  formatOptions,
  testId,
}: NumberFieldProps) {
  const ids = useFieldIds(name, description, error);
  return (
    <AriaNumberField
      className={f.field}
      name={name}
      value={value ?? Number.NaN}
      onChange={(next) => {
        onChange(Number.isNaN(next) ? null : next);
      }}
      {...(onBlur ? { onBlur } : {})}
      {...(minValue === undefined ? {} : { minValue })}
      {...(maxValue === undefined ? {} : { maxValue })}
      {...(step === undefined ? {} : { step })}
      {...(formatOptions ? { formatOptions } : {})}
      isRequired={isRequired ?? false}
      isDisabled={isDisabled ?? false}
      isReadOnly={isReadOnly ?? false}
      isInvalid={Boolean(error)}
      commitBehavior="validate"
      validationBehavior="aria"
    >
      <Label className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </Label>
      <Input id={ids.id} className={f['field__control']} data-testid={testId} />
      {description ? (
        <AriaText slot="description" className={f['field__description']}>
          {description}
        </AriaText>
      ) : null}
      <FieldError className={f['field__error']}>{error}</FieldError>
    </AriaNumberField>
  );
}
