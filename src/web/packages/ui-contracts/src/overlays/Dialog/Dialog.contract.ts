import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface DialogProps extends BaseProps {
  isOpen: boolean;
  onOpenChange: (isOpen: boolean) => void;
  title: string;
  children: ReactNode;
  /** Action buttons, rendered last. */
  actions?: ReactNode;
  /** `alertdialog` for confirmations that interrupt. */
  role?: 'dialog' | 'alertdialog';
  /** Escape and backdrop close the dialog. Default true. */
  isDismissable?: boolean;
}
