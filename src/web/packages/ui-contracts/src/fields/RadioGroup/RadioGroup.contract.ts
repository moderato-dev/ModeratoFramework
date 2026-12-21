import type { FieldBaseProps } from '../field-base.contract.js';
import type { Option } from '../option.contract.js';

export interface RadioGroupProps extends FieldBaseProps {
  options: readonly Option[];
  value: string | null;
  onChange: (value: string) => void;
  orientation?: 'horizontal' | 'vertical';
}
