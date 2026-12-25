import type { TemplateFieldProps } from '@moderato-dev/ui-markdown-contracts';
import { FormIdContext, useUiEnvironment } from '@moderato-dev/ui-contracts';
import { use, useId, type RefObject } from 'react';
import { FieldOptions, optionId } from './FieldOptions.js';
import styles from './TemplateField.module.css';
import { useTemplateText } from './useTemplateText.js';

/** A native text field: only the list of fields and the buttons are added, the text stays as typed. */
export function TemplateField(props: TemplateFieldProps) {
  const { name, label, description, error, isRequired, isDisabled, isReadOnly } = props;
  const { value, onChange, onBlur, fields, blocks = [], rows, maxLength, testId } = props;
  const messages = useUiEnvironment().messages.templateField;
  const { control, isOpen, options, active, ...text } = useTemplateText({
    value,
    onChange,
    fields,
  });
  const fallbackId = useId();
  const formId = use(FormIdContext);
  const id = `${formId ?? fallbackId}-${name}`;
  const listId = `${id}-fields`;
  const descriptionId = description ? `${id}-description` : undefined;
  const errorId = error ? `${id}-error` : undefined;
  const isEditable = !isDisabled && !isReadOnly;
  const common = {
    id,
    name,
    value,
    maxLength,
    required: isRequired,
    disabled: isDisabled,
    readOnly: isReadOnly,
    className: styles.control,
    autoComplete: 'off',
    'aria-invalid': error ? true : undefined,
    'aria-describedby': [descriptionId, errorId].filter(Boolean).join(' ') || undefined,
    'aria-autocomplete': 'list',
    'aria-controls': isOpen ? listId : undefined,
    'aria-activedescendant': isOpen ? optionId(listId, active) : undefined,
    'data-testid': testId,
    onKeyDown: text.onKeyDown,
    onFocus: text.onFocus,
    onBlur: () => {
      text.close();
      onBlur?.();
    },
  } as const;
  return (
    <div className={styles.field}>
      <label htmlFor={id} className={styles.label}>
        {label}
        {isRequired ? (
          <span className={styles.required} aria-hidden="true">
            {' *'}
          </span>
        ) : null}
      </label>
      {isEditable ? (
        <div className={styles.tools}>
          <button type="button" className={styles.tool} onClick={text.startField}>
            {messages.insertField}
          </button>
          {blocks.map((block) => (
            <button
              key={block.label}
              type="button"
              className={styles.tool}
              onClick={() => {
                text.addBlock(block.text);
              }}
            >
              {block.label}
            </button>
          ))}
        </div>
      ) : null}
      <div className={styles.box}>
        {rows ? (
          <textarea
            {...common}
            ref={control as RefObject<HTMLTextAreaElement>}
            rows={rows}
            onChange={(event) => {
              text.onType(event.target);
            }}
            onSelect={(event) => {
              text.onSelect(event.currentTarget);
            }}
          />
        ) : (
          <input
            {...common}
            ref={control as RefObject<HTMLInputElement>}
            type="text"
            onChange={(event) => {
              text.onType(event.target);
            }}
            onSelect={(event) => {
              text.onSelect(event.currentTarget);
            }}
          />
        )}
        {isOpen ? (
          <FieldOptions
            id={listId}
            label={messages.fields}
            options={options}
            active={active}
            onChoose={text.choose}
          />
        ) : null}
      </div>
      <span role="status" className={styles.status}>
        {isOpen ? messages.found(options.length) : ''}
      </span>
      {description ? (
        <p id={descriptionId} className={styles.description}>
          {description}
        </p>
      ) : null}
      {error ? (
        <p id={errorId} className={styles.error}>
          {error}
        </p>
      ) : null}
    </div>
  );
}
