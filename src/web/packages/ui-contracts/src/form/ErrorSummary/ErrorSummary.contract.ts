import type { BaseProps } from '../../base.js';

export interface ErrorSummaryItem {
  /** Field name; the summary links to the field (`#<name>`). */
  name: string;
  message: string;
}

export interface ErrorSummaryProps extends BaseProps {
  title: string;
  errors: readonly ErrorSummaryItem[];
  /** Move focus to the summary when it appears (after a failed submit). Default true. */
  focusOnChange?: boolean;
}
