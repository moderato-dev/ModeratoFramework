import type { ReactNode } from 'react';
import type { BaseProps, Space } from '../../base.js';

/**
 * Puts things below or next to each other with equal space: the default for layout. Equal columns: `Grid`.
 * @keyboard None: not interactive.
 * @a11y No role: screen readers follow the order of the children.
 * @behaviour Only the gap makes space: the children have no outer margin.
 */
export interface StackProps extends BaseProps {
  /** The things to place. */
  children: ReactNode;
  /** `row` next to each other, `column` below each other. @defaultValue `'column'` */
  direction?: 'row' | 'column';
  /** Space between the children. @defaultValue `'md'` */
  gap?: Space;
  /** Place across the direction, e.g. `center` for a button next to text. */
  align?: 'start' | 'center' | 'end' | 'stretch' | 'baseline';
  /** Place along the direction; `between` pushes the first and last child to the sides. */
  justify?: 'start' | 'center' | 'end' | 'between';
  /** A row that does not fit continues on the next line. @defaultValue `false` */
  wrap?: boolean;
}
