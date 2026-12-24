import type { FieldBaseProps } from '../field-base.contract.js';

/**
 * A calendar date without a time, typed or picked from a calendar. With a time: `DateTimeField`.
 * @keyboard Typing or Up and Down change the day, month or year; Left and Right move between them. In the calendar: arrow keys move, Enter chooses, Escape closes.
 * @a11y A labelled group with one spin button for day, month and year each, in the order of the language.
 * @behaviour Changes only with a complete date, or with `null` when it is cleared.
 */
export interface DateFieldProps extends FieldBaseProps {
  /** ISO calendar date `YYYY-MM-DD` (the API format), or `null`. */
  value: string | null;
  /** The user entered a complete date, or cleared it (`null`). */
  onChange: (value: string | null) => void;
  /** First date the calendar offers (`YYYY-MM-DD`); put the limit in the form schema too. */
  minValue?: string;
  /** Last date the calendar offers (`YYYY-MM-DD`); put the limit in the form schema too. */
  maxValue?: string;
}
