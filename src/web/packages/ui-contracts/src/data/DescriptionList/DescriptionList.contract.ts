import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Facts about one thing as term and value: the read-only details of a record. Many records: `Table`.
 * @keyboard None: not interactive.
 * @a11y A native `<dl>`: a screen reader reads each value with its term.
 * @behaviour Shows the items in the given order.
 * @behaviour A long value without spaces, such as an ID, wraps.
 */
export interface DescriptionListProps extends BaseProps {
  /** The facts; each `term` is used once. */
  items: readonly { term: string; description: ReactNode }[];
}
