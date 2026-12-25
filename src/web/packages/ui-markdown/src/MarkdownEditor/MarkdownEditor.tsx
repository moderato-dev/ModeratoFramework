import type { MarkdownEditorProps } from '@moderato-dev/ui-markdown-contracts';
import { FormIdContext, useUiEnvironment } from '@moderato-dev/ui-contracts';
import { lazy, Suspense, use, useId } from 'react';
import styles from './MarkdownEditor.module.css';

// The editor library is a chunk of its own: only a page that edits loads it.
const EditorSurface = lazy(() => import('./EditorSurface.js'));

/** A field around Milkdown: label, help and error as the other fields; the Markdown is the value. */
export function MarkdownEditor(props: MarkdownEditorProps) {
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
    placeholder,
    testId,
  } = props;
  const { messages } = useUiEnvironment();
  const id = useId();
  const formId = use(FormIdContext);
  const fieldId = formId ? `${formId}-${name}` : undefined;
  const labelId = `${id}-label`;
  const descriptionId = description ? `${id}-description` : undefined;
  const errorId = error ? `${id}-error` : undefined;
  const describedBy = [descriptionId, errorId].filter(Boolean).join(' ') || undefined;
  const isEditable = !isDisabled && !isReadOnly;
  return (
    <div
      className={styles.field}
      data-testid={testId}
      data-name={name}
      data-invalid={error ? '' : undefined}
      data-disabled={isDisabled ? '' : undefined}
    >
      <span id={labelId} className={styles.label}>
        {label}
        {isRequired ? (
          <span className={styles.required} aria-hidden="true">
            {' *'}
          </span>
        ) : null}
      </span>
      <div className={styles.box}>
        <Suspense fallback={<p className={styles.loading}>{messages.markdownEditor.loading}</p>}>
          <EditorSurface
            value={value}
            onChange={onChange}
            onBlur={onBlur}
            id={fieldId}
            labelId={labelId}
            describedBy={describedBy}
            isInvalid={Boolean(error)}
            isRequired={isRequired}
            isEditable={isEditable}
            placeholder={placeholder}
          />
        </Suspense>
      </div>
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
