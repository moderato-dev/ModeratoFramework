import type { BaseProps } from '../base.js';

/** Shared by every field: label, help, error and native validation attributes. */
export interface FieldBaseProps extends BaseProps {
  /** Form field name; also used for `id`, error mapping and the error summary link. */
  name: string;
  label: string;
  description?: string;
  /** Translated error; sets `aria-invalid` and links the message via `aria-describedby`. */
  error?: string | undefined;
  isRequired?: boolean;
  isDisabled?: boolean;
  isReadOnly?: boolean;
  onBlur?: () => void;
}
