import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/** Heading level: `1` is the page title. */
export type HeadingLevel = 1 | 2 | 3 | 4 | 5 | 6;

/**
 * Heading of a section. The title of the page: `PageHeader`; of a card: `title` of `Card`.
 * @keyboard None: not interactive.
 * @a11y A native `<h1>` to `<h6>`: screen readers jump between them, so skip no level.
 * @behaviour The level decides the size.
 */
export interface HeadingProps extends BaseProps {
  /** Level in the page; `1` is the page title. */
  level: HeadingLevel;
  /** The text. */
  children: ReactNode;
}
