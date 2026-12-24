import type { FieldBaseProps } from '../field-base.contract.js';
import type { Option } from '../option.contract.js';

/**
 * Choose one of two to five options that are all visible. More options: `Select`.
 * @keyboard Tab enters the group at the chosen option; arrow keys choose another one.
 * @a11y A `radiogroup` named by `label`, with native radios.
 * @behaviour Controlled. A chosen option cannot be cleared: add an option for "none".
 */
export interface RadioGroupProps extends Omit<FieldBaseProps, 'isReadOnly'> {
  /** The options, in the order shown. */
  options: readonly Option[];
  /** `value` of the chosen option, or `null` for none yet. */
  value: string | null;
  /** The user chose another option; gets its `value`. */
  onChange: (value: string) => void;
  /** `horizontal` for two or three short options. @defaultValue `'vertical'` */
  orientation?: 'horizontal' | 'vertical';
}
