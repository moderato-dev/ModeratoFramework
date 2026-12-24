import type { ReactNode } from 'react';
import type { BaseProps, Space } from '../../base.js';

/**
 * Equal columns, as many as fit: cards, tiles. One row or column: `Stack`; records: `Table`.
 * @keyboard None: not interactive.
 * @a11y No role: screen readers follow the order of the children.
 * @behaviour On a narrow screen the columns wrap down to one; no breakpoints to set.
 */
export interface GridProps extends BaseProps {
  /** The cells. */
  children: ReactNode;
  /** Narrowest width of a column before the row wraps. @defaultValue `'md'` */
  minColumnWidth?: 'sm' | 'md' | 'lg';
  /** Space between the cells. @defaultValue `'md'` */
  gap?: Space;
}
