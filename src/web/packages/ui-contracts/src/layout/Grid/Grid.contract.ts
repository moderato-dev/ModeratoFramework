import type { ReactNode } from 'react';
import type { BaseProps, Space } from '../../base.js';

export interface GridProps extends BaseProps {
  children: ReactNode;
  /** Minimum column width token; columns repeat to fill the row. */
  minColumnWidth?: 'sm' | 'md' | 'lg';
  gap?: Space;
}
