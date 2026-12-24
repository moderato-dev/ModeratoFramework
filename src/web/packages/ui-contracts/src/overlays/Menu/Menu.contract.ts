import type { BaseProps } from '../../base.js';

/** One action in the menu. */
export interface MenuItem {
  /** Unique in the menu; given to `onAction`. */
  id: string;
  /** Text of the action. */
  label: string;
  /** Visible, but cannot be chosen. @defaultValue `false` */
  isDisabled?: boolean;
  /** `danger` for an action that deletes. @defaultValue `'neutral'` */
  tone?: 'neutral' | 'danger';
}

/**
 * A button that opens a list of actions, for example per record. To choose a value: `Select`.
 * @keyboard Enter, Space or Down opens it; arrow keys and typing move to an action; Enter runs it; Escape closes it.
 * @a11y A button with a popup and a `menu`; the focus returns to the button.
 * @behaviour Closes after an action.
 */
export interface MenuProps extends BaseProps {
  /** Text of the button. */
  label: string;
  /** The actions, in the order shown. */
  items: readonly MenuItem[];
  /** The user chose an action; gets its `id`. */
  onAction: (id: string) => void;
}
