import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface HeadingProps extends BaseProps {
  level: 1 | 2 | 3 | 4 | 5 | 6;
  children: ReactNode;
}
