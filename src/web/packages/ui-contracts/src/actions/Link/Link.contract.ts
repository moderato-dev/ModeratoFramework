import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Goes to another page of the app or to another site. To start an action: `Button`.
 * @keyboard Enter follows the link.
 * @a11y A native `<a href>`: the text says where it goes, never "click here".
 * @behaviour A plain click navigates inside the app without a page load; a modified click (Ctrl, Shift, middle) does what the browser does.
 */
export interface LinkProps extends BaseProps {
  /** App path (`/accounts/42`), or an absolute URL with `isExternal`. */
  to: string;
  /** Text that names the target. */
  children: ReactNode;
  /** Another site: the browser navigates, not the app. @defaultValue `false` */
  isExternal?: boolean;
  /** `inline` in running text, `standalone` on its own line. @defaultValue `'inline'` */
  variant?: 'inline' | 'standalone';
}
