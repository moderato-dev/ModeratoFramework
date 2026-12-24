import type { FieldBaseProps } from '../field-base.contract.js';

/**
 * A number or an amount, written the way the user's language does (`1.234,5`). Digits that are no quantity (IBAN, postal code): `TextField`.
 * @keyboard Up and Down change the number by `step`; Home and End go to the limits.
 * @a11y A labelled text input that brings up the number keyboard on a phone.
 * @behaviour Reads and formats the number when the user leaves the field; a number outside the limits stays as typed, the form schema refuses it.
 */
export interface NumberFieldProps extends FieldBaseProps {
  /** The number, or `null` when empty. */
  value: number | null;
  /** The user entered another number, or emptied the field (`null`). */
  onChange: (value: number | null) => void;
  /** Lowest number for the arrow keys; put the limit in the form schema too. */
  minValue?: number;
  /** Highest number for the arrow keys; put the limit in the form schema too. */
  maxValue?: number;
  /** How much an arrow key adds; a typed number may lie between two steps. @defaultValue `1` */
  step?: number;
  /** How the number is shown, e.g. `{ style: 'currency', currency: 'EUR' }`. */
  formatOptions?: Intl.NumberFormatOptions;
}
