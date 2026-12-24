import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * `ToggleButton`s that belong together: a row of seats, text styles, filters. One of a few that is saved with a form: `RadioGroup`.
 * @keyboard One stop for Tab, which returns to the button used last; the arrow keys move between the buttons and skip disabled ones.
 * @a11y A named `toolbar`.
 * @behaviour Holds no state: each button has its own `isSelected`. For one pressed at a time, let `onChange` of a button release the others.
 * @behaviour Buttons that do not fit continue on the next line.
 */
export interface ToggleButtonGroupProps extends BaseProps {
  /** The `ToggleButton`s. */
  children: ReactNode;
  /** Name of the group for a screen reader, e.g. "Row A". */
  'aria-label': string;
}
