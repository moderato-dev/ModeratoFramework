import type { BaseProps } from '../../base.js';

export interface SpinnerProps extends BaseProps {
  /** Announced text (`role=status`). */
  label: string;
  size?: 'sm' | 'md' | 'lg';
}
