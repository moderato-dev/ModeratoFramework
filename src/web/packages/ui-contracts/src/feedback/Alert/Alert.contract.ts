import type { ReactNode } from 'react';
import type { BaseProps, Tone } from '../../base.js';

export interface AlertProps extends BaseProps {
  tone: Exclude<Tone, 'neutral'>;
  title?: string;
  children: ReactNode;
  actions?: ReactNode;
  /** `assertive` interrupts (errors after an action); default `polite` for info/success. */
  live?: 'polite' | 'assertive' | 'off';
}
