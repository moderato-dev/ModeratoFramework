import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

export interface FormProps extends BaseProps {
  /** Called on submit; the adapter prevents the native submit and disables browser validation bubbles. */
  onSubmit: () => void;
  children: ReactNode;
  'aria-label'?: string;
  /** Rendered above the fields, e.g. an `ErrorSummary`. */
  summary?: ReactNode;
}
