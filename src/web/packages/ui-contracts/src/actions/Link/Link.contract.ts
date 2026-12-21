import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface LinkProps extends BaseProps {
  /** App path (`/accounts/42`) or absolute URL when `isExternal`. */
  to: string;
  children: ReactNode;
  isExternal?: boolean;
  variant?: 'inline' | 'standalone';
}
