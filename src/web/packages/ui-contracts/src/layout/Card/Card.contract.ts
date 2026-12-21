import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface CardProps extends BaseProps {
  title?: string;
  headingLevel?: 2 | 3 | 4;
  children: ReactNode;
  actions?: ReactNode;
}
