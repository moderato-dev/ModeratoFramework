import type { ReactNode } from 'react';
import type { BaseProps, Tone } from '../../base.js';

/**
 * A short category or label next to a name or in a table cell. The status of a record: `StatusBadge`; a message: `Alert`.
 * @keyboard None: not interactive.
 * @a11y Plain text; the text carries the meaning, the colour only supports it.
 * @behaviour A change is not announced.
 */
export interface BadgeProps extends BaseProps {
  /** Meaning and colour. @defaultValue `'neutral'` */
  tone?: Tone;
  /** One or two words. */
  children: ReactNode;
}
