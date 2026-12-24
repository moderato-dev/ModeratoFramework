import type { ReactNode, Ref } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Starts an action: save, open a dialog, submit a form. To go to another page: `Link`.
 * @keyboard Enter or Space presses it.
 * @a11y A native `<button>`; an icon-only one needs `aria-label`. `aria-busy` announces a pending action.
 * @behaviour Pending: keeps the focus, ignores presses. Disabled: cannot get the focus.
 * @behaviour Takes the focus on the click, not on the press: a field that shows its error on blur moves nothing under the pointer.
 */
export interface ButtonProps extends BaseProps {
  /** Text, or an icon with an `aria-label`. */
  children: ReactNode;
  /** `primary`: the main action, one per page or dialog; `danger`: deletes or cannot be undone; `ghost`: least visible. @defaultValue `'secondary'` */
  variant?: 'primary' | 'secondary' | 'danger' | 'ghost';
  /** `sm` for a button in a card, table row or alert. @defaultValue `'md'` */
  size?: 'sm' | 'md';
  /** `submit` for the button that submits its `Form`. @defaultValue `'button'` */
  type?: 'button' | 'submit' | 'reset';
  /** The action is not possible now; say why near the button. @defaultValue `false` */
  isDisabled?: boolean;
  /** The action runs: shows progress and ignores presses. @defaultValue `false` */
  isPending?: boolean;
  /** The user pressed the button, by pointer or keyboard. Leave out for `type="submit"`: `Form` has `onSubmit`. */
  onPress?: () => void;
  /** Accessible name; required when `children` is not text. */
  'aria-label'?: string;
  /** The `<button>` element, for example to move the focus to it. */
  ref?: Ref<HTMLButtonElement>;
}
