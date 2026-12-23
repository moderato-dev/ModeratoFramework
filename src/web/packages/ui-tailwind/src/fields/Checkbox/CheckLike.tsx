import type { CheckboxProps } from '@moderato-dev/ui-contracts';
import { useEffect, useRef } from 'react';
import styles from '../fields.module.css';
import { FieldHelp } from '../../shared/FieldHelp.js';
import { LabelText } from '../../shared/LabelText.js';
import { fieldStyles as f, useFieldIds } from '../../shared/shared.js';

export function CheckLike({ role, props }: { role?: 'switch'; props: CheckboxProps }) {
  const {
    name,
    label,
    description,
    error,
    isRequired,
    isDisabled,
    isSelected,
    onChange,
    onBlur,
    isIndeterminate,
    testId,
  } = props;
  const ids = useFieldIds(name, description, error);
  const ref = useRef<HTMLInputElement>(null);
  useEffect(() => {
    if (ref.current) {
      ref.current.indeterminate = Boolean(isIndeterminate);
    }
  }, [isIndeterminate]);
  return (
    <div className={styles.check}>
      <input
        ref={ref}
        id={ids.id}
        name={name}
        type="checkbox"
        role={role}
        className={role === 'switch' ? styles.switch : styles['check__input']}
        checked={isSelected}
        required={isRequired}
        disabled={isDisabled}
        aria-invalid={error ? true : undefined}
        aria-describedby={ids.describedBy}
        data-testid={testId}
        onBlur={onBlur}
        onChange={(e) => {
          onChange(e.target.checked);
        }}
      />
      <div className={styles['check__text']}>
        <label htmlFor={ids.id} className={f['field__label']}>
          <LabelText label={label} isRequired={isRequired} />
        </label>
        <FieldHelp ids={ids} description={description} error={error} />
      </div>
    </div>
  );
}
