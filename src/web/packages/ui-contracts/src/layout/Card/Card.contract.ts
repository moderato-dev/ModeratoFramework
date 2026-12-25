import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/** Heading levels a card can use. */
export type CardHeadingLevel = 2 | 3 | 4;

/**
 * A framed block of content that belongs together, for example in a `Grid`.
 * @keyboard None of its own; the content is in the tab order.
 * @a11y With a `title` a named region with a heading; without one a plain block.
 * @behaviour The card itself cannot be clicked: put a `Link` or `Button` in it.
 * @behaviour A long word in the title wraps.
 */
export interface CardProps extends BaseProps {
  /** Heading of the card. */
  title?: string;
  /** Level of the heading: one below the heading above the card. @defaultValue `2` */
  headingLevel?: CardHeadingLevel;
  /** The content. */
  children: ReactNode;
  /** Buttons or links next to the title. */
  actions?: ReactNode;
}
