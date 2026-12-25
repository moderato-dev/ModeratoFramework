import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Extra information or a small panel behind a button, without blocking the page. A decision: `Dialog`; actions: `Menu`.
 * @keyboard Enter or Space opens and closes it; Escape closes it.
 * @a11y A button that tells whether the panel is open; the panel follows it in the tab order.
 * @behaviour Closes on a click outside and when a link inside is followed. Never higher than the room in the window: longer content scrolls inside. Keeps its own state: it cannot be opened from code.
 */
export interface PopoverProps extends BaseProps {
  /** Text or content of the button. */
  trigger: ReactNode;
  /** Accessible name of the button when `trigger` is not text. */
  triggerLabel?: string;
  /** Content of the panel. */
  children: ReactNode;
}
