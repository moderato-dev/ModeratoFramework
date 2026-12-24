import type { FieldBaseProps } from '../field-base.contract.js';

/**
 * A moment: a calendar date with a time, typed or picked from a calendar. Only the day: `DateField`.
 * @keyboard Typing or Up and Down change the day, month, year, hour or minute; Left and Right move between them. In the calendar: arrow keys move, Enter chooses, Escape closes.
 * @a11y A labelled group with one spin button per part, in the order of the language.
 * @behaviour Shows and reads the time in the time zone of the browser, with 12 or 24 hours as in the language.
 * @behaviour Changes only with a complete date and time, or with `null` when it is cleared. A day chosen in the calendar keeps the time; without one it starts at midnight.
 */
export interface DateTimeFieldProps extends FieldBaseProps {
  /** ISO instant with a zone or offset (`2026-12-10T19:00:00Z`, the API format), or `null`. */
  value: string | null;
  /** The user entered a complete date and time, or cleared it (`null`). Always UTC with milliseconds (`2026-12-10T19:00:00.000Z`), so two values compare as text. */
  onChange: (value: string | null) => void;
  /** First moment the calendar offers (ISO instant); put the limit in the form schema too. */
  minValue?: string;
  /** Last moment the calendar offers (ISO instant); put the limit in the form schema too. */
  maxValue?: string;
}
