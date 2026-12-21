import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface EmptyStateProps extends BaseProps {
  title: string;
  description?: string;
  action?: ReactNode;
}
