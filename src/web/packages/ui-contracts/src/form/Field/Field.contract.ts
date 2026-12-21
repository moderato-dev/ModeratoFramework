import type { ReactNode } from 'react';
import type { FieldBaseProps } from '../../fields/field-base.contract.js';

/** Wiring for a custom control inside `Field`. */
export interface FieldControlProps {
  id: string;
  name: string;
  'aria-describedby'?: string;
  'aria-invalid'?: true;
  'aria-required'?: true;
}

export interface FieldProps extends Omit<FieldBaseProps, 'onBlur'> {
  children: (control: FieldControlProps) => ReactNode;
}
