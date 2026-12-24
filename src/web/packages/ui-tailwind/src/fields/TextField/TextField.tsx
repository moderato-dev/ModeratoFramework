import type { TextFieldProps } from '@moderato-dev/ui-contracts';
import styles from '../fields.module.css';
import { FieldHelp } from '../../shared/FieldHelp.js';
import { LabelText } from '../../shared/LabelText.js';
import { cx, fieldStyles as f, useFieldIds } from '../../shared/shared.js';

/** Native `<input>`/`<textarea>`: native validation attributes for assistive technology; errors rendered here. */
export function TextField(props: TextFieldProps) {
  const {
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
    testId,
    rows,
    type = 'text',
    ...native
  } = props;
  const ids = useFieldIds(name, description, error);
  const common = {
    id: ids.id,
    name,
    value,
    required: isRequired,
    disabled: isDisabled,
    readOnly: isReadOnly,
    'aria-invalid': error ? true : undefined,
    'aria-describedby': ids.describedBy,
    'data-testid': testId,
    onBlur,
    minLength: native.minLength,
    maxLength: native.maxLength,
    placeholder: native.placeholder,
    autoComplete: native.autoComplete,
  } as const;
  return (
    <div className={f.field}>
      <label htmlFor={ids.id} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </label>
      {rows ? (
        <textarea
          {...common}
          rows={rows}
          className={cx(f['field__control'], styles.textarea)}
          onChange={(e) => {
            onChange(e.target.value);
          }}
        />
      ) : (
        <input
          {...common}
          type={type}
          pattern={native.pattern}
          inputMode={native.inputMode}
          className={f['field__control']}
          onChange={(e) => {
            onChange(e.target.value);
          }}
        />
      )}
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}
