import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface DescriptionListProps extends BaseProps {
  items: readonly { term: string; description: ReactNode }[];
}
