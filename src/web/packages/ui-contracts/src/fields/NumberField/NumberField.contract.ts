import type { FieldBaseProps } from '../field-base.contract.js';

export interface NumberFieldProps extends FieldBaseProps {
  value: number | null;
  onChange: (value: number | null) => void;
  /** Limits and step only steer the arrow keys: a typed number stays as typed, the form schema refuses it. */
  minValue?: number;
  maxValue?: number;
  step?: number;
  /** Locale-aware display, e.g. `{ style: 'currency', currency: 'EUR' }`. */
  formatOptions?: Intl.NumberFormatOptions;
}
