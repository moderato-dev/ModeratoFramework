import type { BaseProps } from '../../base.js';

/**
 * A short wait of unknown length: content that loads. A task with known progress: `Progress`; a running action: `Button` with `isPending`.
 * @keyboard None: not interactive.
 * @a11y `role="status"`: `label` is announced, not shown.
 * @behaviour Turns until the caller removes it.
 */
export interface SpinnerProps extends BaseProps {
  /** What is loading; read out by screen readers. */
  label: string;
  /** `sm` in text, `lg` for a whole page. @defaultValue `'md'` */
  size?: 'sm' | 'md' | 'lg';
}
