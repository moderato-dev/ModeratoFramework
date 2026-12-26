import { FormIdContext } from '@moderato-dev/ui-contracts';
import { use, useId } from 'react';
import styles from './shared.module.css';

export const cx = (...classes: (string | false | null | undefined)[]): string =>
  classes.filter(Boolean).join(' ');

export { FormIdContext };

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
  return fieldIdsOf(useFieldId(name), description, error);
}

export function fieldIdsOf(
  id: string,
  description: string | undefined,
  error: string | undefined,
): FieldIds {
  const descriptionId = description ? `${id}-description` : undefined;
  const errorId = error ? `${id}-error` : undefined;
  const describedBy = [descriptionId, errorId].filter(Boolean).join(' ') || undefined;
  return { id, descriptionId, errorId, describedBy };
}

export const fieldStyles = styles;
