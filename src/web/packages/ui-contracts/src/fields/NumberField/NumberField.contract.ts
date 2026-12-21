import type { FieldBaseProps } from '../field-base.contract.js';

export interface NumberFieldProps extends FieldBaseProps {
  value: number | null;
  onChange: (value: number | null) => void;
  minValue?: number;
  maxValue?: number;
  step?: number;
  /** Locale-aware display, e.g. `{ style: 'currency', currency: 'EUR' }`. */
  formatOptions?: Intl.NumberFormatOptions;
}
