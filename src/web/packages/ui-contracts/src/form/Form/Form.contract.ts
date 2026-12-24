import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Groups fields with one submit button, with the space between them.
 * @keyboard Enter in a one-line field submits.
 * @a11y A native `<form>`; with `aria-label` screen readers list it as a form.
 * @behaviour Never reloads the page and shows no messages of the browser: validate in `onSubmit`.
 */
export interface FormProps extends BaseProps {
  /** The user submitted the form, with the button or Enter: validate, then save. */
  onSubmit: () => void;
  /** The fields and a `Button` with `type="submit"`. */
  children: ReactNode;
  /** Accessible name of the form. */
  'aria-label'?: string;
  /** Shown above the fields: the `ErrorSummary`. */
  summary?: ReactNode;
}
