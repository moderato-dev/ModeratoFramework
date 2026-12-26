import type { FieldBaseProps } from '../field-base.contract.js';

/**
 * Yes or no that is saved with the form, or one of several choices. Applies immediately: `Switch`; one of a few: `RadioGroup`.
 * Several choices of one field: one `Checkbox` per choice, all with the `name` of the field; its error on the last one.
 * @keyboard Space checks and unchecks it.
 * @a11y A native checkbox with a label and an `id` of its own, also when boxes share a `name`; description and error are linked with `aria-describedby`.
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
