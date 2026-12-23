import type { SelectProps } from '@moderato-dev/ui-contracts';
import styles from '../fields.module.css';
import { FieldHelp } from '../../shared/FieldHelp.js';
import { LabelText } from '../../shared/LabelText.js';
import { cx, fieldStyles as f, useFieldIds } from '../../shared/shared.js';

/** Native `<select>`. */
export function Select({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  value,
  onChange,
  onBlur,
  options,
  placeholder,
  testId,
}: SelectProps) {
  const ids = useFieldIds(name, description, error);
  return (
    <div className={f.field}>
      <label htmlFor={ids.id} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </label>
      <select
        id={ids.id}
        name={name}
        className={cx(f['field__control'], styles.select)}
        value={value ?? ''}
        required={isRequired}
        disabled={isDisabled}
        aria-invalid={error ? true : undefined}
        aria-describedby={ids.describedBy}
        data-testid={testId}
        onBlur={onBlur}
        onChange={(e) => {
          onChange(e.target.value === '' ? null : e.target.value);
        }}
      >
        {placeholder !== undefined || value === null ? (
          <option value="">{placeholder ?? ''}</option>
        ) : null}
        {options.map((o) => (
          <option key={o.value} value={o.value} disabled={o.isDisabled}>
            {o.label}
          </option>
        ))}
      </select>
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}
