import type { ReactNode } from 'react';
import type { FieldBaseProps } from '../../fields/field-base.contract.js';

/** Attributes for the custom control inside a `Field`: spread them on it. */
export interface FieldControlProps {
  /** Links the label to the control. */
  id: string;
  /** Name in the form. */
  name: string;
  /** Links description and error to the control. */
  'aria-describedby'?: string;
  /** Set when the field has an error. */
  'aria-invalid'?: true;
  /** Set when the field is required. */
  'aria-required'?: true;
}

/**
 * Label, help and error around a control that has no field component of its own. First look for one: `TextField`, `Select`, …
 * @keyboard None of its own: the control inside decides.
 * @a11y Links label, description and error to the control through the attributes it hands over.
 * @behaviour Holds no value: the control inside keeps its own `value` and `onChange`.
 */
export interface FieldProps extends Omit<FieldBaseProps, 'onBlur' | 'isDisabled' | 'isReadOnly'> {
  /** Renders the control with the attributes it needs. */
  children: (control: FieldControlProps) => ReactNode;
}
