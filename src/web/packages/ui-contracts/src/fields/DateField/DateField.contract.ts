import type { FieldBaseProps } from '../field-base.contract.js';

export interface DateFieldProps extends FieldBaseProps {
  /** ISO calendar date `YYYY-MM-DD` (the API format), or `null`. */
  value: string | null;
  onChange: (value: string | null) => void;
  minValue?: string;
  maxValue?: string;
}
