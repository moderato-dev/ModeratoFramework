import type { FieldBaseProps } from '../field-base.contract.js';

/**
 * Yes or no that is saved with the form, or one of several choices. Applies immediately: `Switch`; one of a few: `RadioGroup`.
 * @keyboard Space checks and unchecks it.
 * @a11y A native checkbox with a label; description and error are linked with `aria-describedby`.
 * @behaviour Controlled: shows `isSelected`, a click calls `onChange` only.
 */
export interface CheckboxProps extends Omit<FieldBaseProps, 'isReadOnly'> {
  /** Checked or not. */
  isSelected: boolean;
  /** The user checked or unchecked it; gets the new state. */
  onChange: (isSelected: boolean) => void;
  /** Some of the things below it are checked: shows a dash. @defaultValue `false` */
  isIndeterminate?: boolean;
}
