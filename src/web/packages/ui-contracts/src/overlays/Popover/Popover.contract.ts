import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface PopoverProps extends BaseProps {
  /** Text or content of the trigger button. */
  trigger: ReactNode;
  /** Accessible name of the trigger when `trigger` is not text. */
  triggerLabel?: string;
  children: ReactNode;
}
