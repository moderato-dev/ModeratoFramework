import { useUiEnvironment, type FileFieldProps } from '@moderato-dev/ui-contracts';
import { useState } from 'react';
import { useLocale } from 'react-aria-components';
import { formatFileSize } from '../../data/FileList/file-size.js';
import { FieldHelp } from '../../shared/FieldHelp.js';
import { LabelText } from '../../shared/LabelText.js';
import { cx, fieldStyles as f, useFieldIds } from '../../shared/shared.js';
import styles from '../fields.module.css';
import { ChosenFiles } from './ChosenFiles.js';

/** Native `<input type="file">` that covers its drop zone: clicking, the keyboard and dropping are the browser's. */
export function FileField(props: FileFieldProps) {
  const { name, label, description, error, isRequired, isDisabled, isReadOnly, onBlur, testId } =
    props;
  const { types = [], maxSize, allowsMultiple, onSelect } = props;
  const { messages } = useUiEnvironment();
  const { locale } = useLocale();
  const [isDropping, setIsDropping] = useState(false);
  const ids = useFieldIds(name, description, error);
  const hint = [
    types.map((type) => type.toUpperCase()).join(', '),
    maxSize === undefined ? '' : messages.file.maxSize(formatFileSize(maxSize, locale)),
  ]
    .filter(Boolean)
    .join(' · ');
  const hintId = hint ? `${ids.id}-hint` : undefined;
  const describedBy = [hintId, ids.describedBy].filter(Boolean).join(' ') || undefined;

  const endDrop = () => {
    setIsDropping(false);
  };

  return (
    <div className={f.field}>
      <label htmlFor={ids.id} className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </label>
      {isReadOnly ? null : (
        <div className={cx(styles['drop-zone'], isDropping && styles['drop-zone--active'])}>
          <span aria-hidden="true">
            {allowsMultiple ? messages.file.chooseMultiple : messages.file.choose}
          </span>
          {hint ? (
            <span id={hintId} className={styles['drop-zone__hint']}>
              {hint}
            </span>
          ) : null}
          <input
            id={ids.id}
            name={name}
            type="file"
            className={styles['drop-zone__input']}
            accept={types.map((type) => `.${type}`).join(',') || undefined}
            multiple={allowsMultiple}
            required={isRequired}
            disabled={isDisabled}
            aria-invalid={error ? true : undefined}
            aria-describedby={describedBy}
            data-testid={testId}
            onBlur={(event) => {
              // The file picker takes the focus of the window, not of the field.
              if (document.activeElement !== event.target) {
                onBlur?.();
              }
            }}
            onDragEnter={() => {
              setIsDropping(true);
            }}
            onDragLeave={endDrop}
            onDrop={endDrop}
            onChange={(event) => {
              const chosen = Array.from(event.target.files ?? []);
              // Else choosing the same file again reports nothing.
              event.target.value = '';
              if (chosen.length > 0) {
                onSelect(allowsMultiple ? chosen : chosen.slice(0, 1));
              }
            }}
          />
        </div>
      )}
      <ChosenFiles {...props} />
      <FieldHelp ids={ids} description={description} error={error} />
    </div>
  );
}
