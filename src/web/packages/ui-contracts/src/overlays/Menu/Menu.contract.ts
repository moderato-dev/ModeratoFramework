import type { BaseProps } from '../../base.js';

export interface MenuItem {
  id: string;
  label: string;
  isDisabled?: boolean;
  tone?: 'neutral' | 'danger';
}

export interface MenuProps extends BaseProps {
  /** Trigger text. */
  label: string;
  items: readonly MenuItem[];
  onAction: (id: string) => void;
}
