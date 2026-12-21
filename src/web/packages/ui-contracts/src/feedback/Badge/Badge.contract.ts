import type { ReactNode } from 'react';
import type { BaseProps, Tone } from '../../base.js';

export interface BadgeProps extends BaseProps {
  tone?: Tone;
  children: ReactNode;
}
