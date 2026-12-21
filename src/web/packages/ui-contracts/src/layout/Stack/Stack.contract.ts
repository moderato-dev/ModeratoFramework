import type { ReactNode } from 'react';
import type { BaseProps, Space } from '../../base.js';

export interface StackProps extends BaseProps {
  children: ReactNode;
  direction?: 'row' | 'column';
  gap?: Space;
  align?: 'start' | 'center' | 'end' | 'stretch' | 'baseline';
  justify?: 'start' | 'center' | 'end' | 'between';
  wrap?: boolean;
}
