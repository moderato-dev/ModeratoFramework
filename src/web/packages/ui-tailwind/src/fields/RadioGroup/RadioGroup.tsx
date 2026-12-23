import type { RadioGroupProps } from '@moderato-dev/ui-contracts';
import styles from '../fields.module.css';
import { FieldHelp } from '../../shared/FieldHelp.js';
import { LabelText } from '../../shared/LabelText.js';
import { cx, fieldStyles as f, useFieldIds } from '../../shared/shared.js';

/** Native radios (arrow keys, one tab stop) in a labelled `role="radiogroup"`, which carries aria-invalid/required. */
export function RadioGroup({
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
  orientation = 'vertical',
  testId,
}: RadioGroupProps) {
  const ids = useFieldIds(name, description, error);
  const labelId = `${ids.id}-label`;
  return (
    <div
      id={ids.id}
      className={styles['radio-group']}
      role="radiogroup"
      aria-labelledby={labelId}
      aria-required={isRequired ? true : undefined}
      aria-invalid={error ? true : undefined}
      aria-describedby={ids.describedBy}
      aria-disabled={isDisabled ? true : undefined}
      data-testid={testId}
      tabIndex={-1}
    >
      <span id={labelId} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </span>
      <div
        className={cx(
          styles['radio-group__options'],
          orientation === 'horizontal' && styles['radio-group__options--horizontal'],
        )}
      >
        {options.map((o) => (
          <div key={o.value} className={styles.check}>
            <input
              id={`${ids.id}-${o.value}`}
              type="radio"
              name={name}
              value={o.value}
              className={styles['check__input']}
              checked={value === o.value}
              disabled={isDisabled === true || o.isDisabled === true}
              onBlur={onBlur}
              onChange={() => {
                onChange(o.value);
              }}
            />
            <label htmlFor={`${ids.id}-${o.value}`}>{o.label}</label>
          </div>
        ))}
      </div>
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}
