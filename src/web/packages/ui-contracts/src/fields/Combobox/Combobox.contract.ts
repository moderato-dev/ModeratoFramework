import type { FieldBaseProps } from '../field-base.contract.js';

export interface ComboboxItem {
  id: string;
  label: string;
  description?: string;
}

export interface ComboboxProps extends FieldBaseProps {
  items: readonly ComboboxItem[];
  selectedId: string | null;
  onSelectionChange: (id: string | null) => void;
  /** Controlled search text: filter server-side (async) in `onInputChange`. */
  inputValue?: string;
  onInputChange?: (value: string) => void;
  isLoading?: boolean;
  /** Shown when `items` is empty. */
  emptyText?: string;
}
