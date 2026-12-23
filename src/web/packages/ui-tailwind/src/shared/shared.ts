import { createContext, use, useId } from 'react';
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

export const fieldStyles = styles;
