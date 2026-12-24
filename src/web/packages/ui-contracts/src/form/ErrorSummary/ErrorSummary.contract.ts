import type { BaseProps } from '../../base.js';

/** One error of the form. */
export interface ErrorSummaryItem {
  /** `name` of the field; the item links to it. */
  name: string;
  /** Translated error, the same as at the field. */
  message: string;
}

/**
 * All errors of a form after a failed submit, above its fields. In a feature: `FormErrorSummary` of the shell, which fills this in.
 * @keyboard Enter on an error moves the focus to its field.
 * @a11y `role="alert"` named by `title`; gets the focus, so a screen reader reads it first.
 * @behaviour Shows nothing without errors.
 */
export interface ErrorSummaryProps extends BaseProps {
  /** What is wrong in one line, e.g. "Correct 2 fields". */
  title: string;
  /** The errors, in the order of the fields. */
  errors: readonly ErrorSummaryItem[];
  /** Takes the focus when it appears or its errors change. @defaultValue `true` */
  focusOnChange?: boolean;
}
