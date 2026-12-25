import type { ReactNode } from 'react';
import type { BaseProps, Tone } from '../../base.js';

/**
 * A message inside the page that stays: a failure, a warning, a notice. A short confirmation after an action: a toast (`ToastProvider`).
 * @keyboard None of its own; buttons in `actions` are in the tab order.
 * @a11y `role="alert"` (assertive) or `role="status"` (polite); the text says what is wrong, not only the colour.
 * @behaviour Stays until the caller removes it; never takes the focus.
 */
export interface AlertProps extends BaseProps {
  /** Meaning and colour. */
  tone: Exclude<Tone, 'neutral'>;
  /** Short first line. */
  title?: string;
  /** The message. */
  children: ReactNode;
  /** Buttons or links that help to solve it. */
  actions?: ReactNode;
  /** How it is announced: `assertive` interrupts, `off` for a notice that was already there. @defaultValue `'assertive'` for danger and warning, `'polite'` for info and success */
  live?: 'polite' | 'assertive' | 'off';
  /** The failure this alert answers: each new value scrolls the alert into view, when it is not. For the answer to a button further down the page (`FormProblem` does it). */
  scrollIntoViewFor?: unknown;
}
