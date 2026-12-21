import type { FieldBaseProps } from '../field-base.contract.js';

export interface TextFieldProps extends FieldBaseProps {
  value: string;
  onChange: (value: string) => void;
  type?: 'text' | 'email' | 'tel' | 'url' | 'password' | 'search';
  minLength?: number;
  maxLength?: number;
  pattern?: string;
  autoComplete?: string;
  placeholder?: string;
  /** Renders a `<textarea>` with this many rows. */
  rows?: number;
  inputMode?: 'text' | 'numeric' | 'decimal' | 'email' | 'tel' | 'url' | 'search' | 'none';
}
