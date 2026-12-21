import type { ReactNode, Ref } from 'react';
import type { BaseProps } from '../../base.js';

export interface ButtonProps extends BaseProps {
  children: ReactNode;
  variant?: 'primary' | 'secondary' | 'danger' | 'ghost';
  size?: 'sm' | 'md';
  /** Default `button`; `submit` inside a `Form`. */
  type?: 'button' | 'submit' | 'reset';
  isDisabled?: boolean;
  /** Shows progress, keeps focus, ignores presses; announced via `aria-busy`. */
  isPending?: boolean;
  onPress?: () => void;
  /** Required when `children` is not text (icon-only button). */
  'aria-label'?: string;
  ref?: Ref<HTMLButtonElement>;
}
