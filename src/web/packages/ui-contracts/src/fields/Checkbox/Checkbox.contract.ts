import type { FieldBaseProps } from '../field-base.contract.js';

export interface CheckboxProps extends Omit<FieldBaseProps, 'isReadOnly'> {
  isSelected: boolean;
  onChange: (isSelected: boolean) => void;
  isIndeterminate?: boolean;
}
