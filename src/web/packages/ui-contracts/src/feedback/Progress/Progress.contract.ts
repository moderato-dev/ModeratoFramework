import type { BaseProps } from '../../base.js';

/**
 * How far a longer task is: an upload, an export. A short wait of unknown length: `Spinner`.
 * @keyboard None: not interactive.
 * @a11y A native `<progress>` with a visible label.
 * @behaviour Without `value` it moves without showing how far the task is.
 */
export interface ProgressProps extends BaseProps {
  /** What is running. */
  label: string;
  /** How far, from 0 to `max`; leave out when unknown. */
  value?: number;
  /** The value at which the task is done. @defaultValue `100` */
  max?: number;
}
