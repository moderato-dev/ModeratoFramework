import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface TabItem {
  id: string;
  label: string;
  content: ReactNode;
  isDisabled?: boolean;
}

export interface TabsProps extends BaseProps {
  'aria-label': string;
  tabs: readonly TabItem[];
  /** Controlled selection (keep it in the URL). */
  selectedId?: string;
  onSelectionChange?: (id: string) => void;
}
