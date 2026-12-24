import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Shown where a list or table would be when there is nothing yet, with the first step.
 * @keyboard None of its own; `action` is in the tab order.
 * @a11y Plain text, no heading; not announced.
 * @behaviour Not for an error (`Alert`) and not while loading (`Spinner`).
 */
export interface EmptyStateProps extends BaseProps {
  /** What is missing, e.g. "No payments yet". */
  title: string;
  /** Why, or what will appear here. */
  description?: string;
  /** The first step: a `Button` or `Link`. */
  action?: ReactNode;
}
