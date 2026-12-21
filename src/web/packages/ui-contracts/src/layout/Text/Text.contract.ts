import type { ReactNode } from 'react';
import type { BaseProps, Tone } from '../../base.js';

export interface TextProps extends BaseProps {
  children: ReactNode;
  tone?: 'default' | 'muted' | Exclude<Tone, 'neutral' | 'info'>;
  size?: 'sm' | 'md' | 'lg';
  weight?: 'regular' | 'bold';
}
