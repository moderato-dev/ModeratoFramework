import { createContext, use, useId, type ReactNode } from 'react';
import styles from './shared.module.css';

export const cx = (...classes: (string | false | null | undefined)[]): string =>
  classes.filter(Boolean).join(' ');

/** Gives the fields of one form unique ids, so the error summary can link to them. */
export const FormIdContext = createContext<string | null>(null);

/** Id of a field input: `<form id>-<name>` inside a Form, else a unique id. */
export function useFieldId(name: string): string {
  const prefix = use(FormIdContext);
  const fallback = useId();
  return prefix ? `${prefix}-${name}` : `${fallback}-${name}`;
}

export interface FieldIds {
  id: string;
  descriptionId: string | undefined;
  errorId: string | undefined;
  describedBy: string | undefined;
}

export function useFieldIds(
  name: string,
  description: string | undefined,
  error: string | undefined,
): FieldIds {
  const id = useFieldId(name);
  const descriptionId = description ? `${id}-description` : undefined;
  const errorId = error ? `${id}-error` : undefined;
  const describedBy = [descriptionId, errorId].filter(Boolean).join(' ') || undefined;
  return { id, descriptionId, errorId, describedBy };
}

export function VisuallyHidden({ children }: { children: ReactNode }) {
  return <span className={styles['visually-hidden']}>{children}</span>;
}

/** Label text with a visual required marker; `required` on the control tells assistive technology. */
export function LabelText({
  label,
  isRequired,
}: {
  label: string;
  isRequired?: boolean | undefined;
}) {
  return (
    <>
      {label}
      {isRequired ? (
        <span className={styles['field__required']} aria-hidden="true">
          {' *'}
        </span>
      ) : null}
    </>
  );
}

export function FieldHelp({
  ids,
  description,
  error,
}: {
  ids: FieldIds;
  description?: string | undefined;
  error?: string | undefined;
}) {
  return (
    <>
      {description ? (
        <p id={ids.descriptionId} className={styles['field__description']}>
          {description}
        </p>
      ) : null}
      {error ? (
        <p id={ids.errorId} className={styles['field__error']}>
          {error}
        </p>
      ) : null}
    </>
  );
}

export const fieldStyles = styles;
