import type { BaseProps } from '../../base.js';

export interface ProgressProps extends BaseProps {
  label: string;
  /** Omit for indeterminate progress. */
  value?: number;
  max?: number;
}
