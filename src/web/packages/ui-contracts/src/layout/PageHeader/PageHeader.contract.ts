import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface PageHeaderProps extends BaseProps {
  /** The page's `h1`. */
  title: string;
  description?: string;
  actions?: ReactNode;
  breadcrumbs?: readonly { label: string; to?: string }[];
}
