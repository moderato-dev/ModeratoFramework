import type { BaseProps } from '../base.js';

/** Shared by every field: label, help, error and state. */
export interface FieldBaseProps extends BaseProps {
  /** Name in the form; also used for the `id` and the link from the `ErrorSummary`. */
  name: string;
  /** Text above or next to the field, always visible. */
  label: string;
  /** Help that stays visible below the field. */
  description?: string;
  /** Translated error below the field; sets `aria-invalid`. */
  error?: string | undefined;
  /** Marks the field as required; the form schema does the check. @defaultValue `false` */
  isRequired?: boolean;
  /** Cannot be used now. @defaultValue `false` */
  isDisabled?: boolean;
  /** Shows a value that can be read and copied, not changed. @defaultValue `false` */
  isReadOnly?: boolean;
  /** The user left the field: the moment to validate it. */
  onBlur?: () => void;
}
