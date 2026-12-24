import type { ReactNode } from 'react';
import type { BaseProps, Tone } from '../../base.js';

/**
 * A paragraph. A title: `Heading`; a message that needs attention: `Alert`.
 * @keyboard None: not interactive.
 * @a11y A native `<p>`; the words carry the meaning, not only the colour.
 * @behaviour Long text wraps.
 */
export interface TextProps extends BaseProps {
  /** The text; may contain a `Link`. */
  children: ReactNode;
  /** Meaning and colour; `muted` for less important text. @defaultValue `'default'` */
  tone?: 'default' | 'muted' | Exclude<Tone, 'neutral' | 'info'>;
  /** Size of the letters. @defaultValue `'md'` */
  size?: 'sm' | 'md' | 'lg';
  /** `bold` for a value that matters most. @defaultValue `'regular'` */
  weight?: 'regular' | 'bold';
}
