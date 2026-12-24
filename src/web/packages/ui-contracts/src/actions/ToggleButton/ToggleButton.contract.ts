import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * A choice that stays pressed: a seat, bold text, a filter. An action: `Button`; a setting with its own label: `Switch`; yes or no in a form: `Checkbox`.
 * @keyboard Enter or Space presses it; in a `ToggleButtonGroup` the arrow keys move between the buttons.
 * @a11y A native `<button>` with `aria-pressed`. Keep the same text in both states: the state is announced already.
 * @behaviour Controlled. Disabled: cannot get the focus.
 */
export interface ToggleButtonProps extends BaseProps {
  /** Text, or an icon with an `aria-label`. */
  children: ReactNode;
  /** The button is pressed. */
  isSelected: boolean;
  /** The user pressed the button; gets the new state. */
  onChange: (isSelected: boolean) => void;
  /** `sm` for many buttons close together. @defaultValue `'md'` */
  size?: 'sm' | 'md';
  /** Cannot be changed now; say why in the text or near the button. @defaultValue `false` */
  isDisabled?: boolean;
  /** Accessible name; required when `children` is not text. */
  'aria-label'?: string;
}
