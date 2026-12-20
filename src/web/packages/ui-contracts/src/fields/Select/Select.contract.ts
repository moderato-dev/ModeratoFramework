import type { FieldBaseProps } from '../field-base.contract.js';
import type { Option } from '../option.contract.js';

export interface SelectProps extends FieldBaseProps {
  options: readonly Option[];
  value: string | null;
  onChange: (value: string | null) => void;
  /** Shown as the empty first option; omit to force a choice. */
  placeholder?: string;
}
