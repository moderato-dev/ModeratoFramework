import type { FieldBaseProps } from '../field-base.contract.js';

/** One choice in the list. */
export interface ComboboxItem {
  /** Value of the choice. */
  id: string;
  /** Text in the list, and in the field once chosen. */
  label: string;
  /** Second line in the list. */
  description?: string;
}

/**
 * Choose one from a long list by typing: a customer, a country. Up to about fifteen choices: `Select`.
 * @keyboard Typing searches; Up and Down move through the list; Enter chooses; Escape closes the list.
 * @a11y A `combobox` with a `listbox`; the active choice is announced while the focus stays in the field.
 * @behaviour The list opens when the field gets the focus and shows `items` as given: filter them in `onInputChange`, on the server for a long list.
 * @behaviour Only a choice of the list counts: other text disappears when the user leaves the field, an emptied field gives `null`.
 */
export interface ComboboxProps extends FieldBaseProps {
  /** The choices that match the search text. */
  items: readonly ComboboxItem[];
  /** `id` of the chosen item, or `null`. */
  selectedId: string | null;
  /** The user chose an item, or cleared the field (`null`). */
  onSelectionChange: (id: string | null) => void;
  /** The search text: controlled, together with `onInputChange`. */
  inputValue?: string;
  /** The search text changed: load or filter `items`. */
  onInputChange?: (value: string) => void;
  /** The choices are being loaded: the empty list says so. @defaultValue `false` */
  isLoading?: boolean;
  /** Shown in the list when `items` is empty. */
  emptyText?: string;
}
