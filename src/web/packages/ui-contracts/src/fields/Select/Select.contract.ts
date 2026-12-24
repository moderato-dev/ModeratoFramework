import type { FieldBaseProps } from '../field-base.contract.js';
import type { Option } from '../option.contract.js';

/**
 * Choose one of about five to fifteen options from a list that opens. Fewer: `RadioGroup`; a long list to search: `Combobox`.
 * @keyboard Up and Down change the choice; typing jumps to an option; Space opens the list.
 * @a11y A native `<select>` with a label.
 * @behaviour With a `placeholder` the user can go back to no choice (`null`); without one the empty option is gone once something is chosen.
 */
export interface SelectProps extends Omit<FieldBaseProps, 'isReadOnly'> {
  /** The options, in the order shown. */
  options: readonly Option[];
  /** `value` of the chosen option, or `null` for none. */
  value: string | null;
  /** The user chose an option, or the empty one (`null`). */
  onChange: (value: string | null) => void;
  /** Text of the empty first option. */
  placeholder?: string;
}
