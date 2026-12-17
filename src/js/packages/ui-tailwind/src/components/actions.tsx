import { useUiEnvironment, type ButtonProps, type LinkProps } from '@moderato-dev/ui-contracts';
import type { MouseEvent } from 'react';
import styles from './actions.module.css';
import { cx, VisuallyHidden } from './shared.js';

/** Native `<button>`. Pending keeps focus (`aria-disabled`) and ignores presses; `aria-busy` announces it. */
export function Button({
  children,
  variant = 'secondary',
  size = 'md',
  type = 'button',
  isDisabled,
  isPending,
  onPress,
  testId,
  ref,
  ...aria
}: ButtonProps) {
  const { messages } = useUiEnvironment();
  return (
    <button
      ref={ref}
      type={type}
      className={cx(styles.button, styles[`button--${variant}`], size === 'sm' && styles['button--sm'])}
      disabled={isDisabled}
      aria-disabled={isPending ? true : undefined}
      aria-busy={isPending ? true : undefined}
      aria-label={aria['aria-label']}
      data-testid={testId}
      onClick={(event) => {
        if (isPending) {
          event.preventDefault();
          return;
        }
        onPress?.();
      }}
    >
      {isPending ? <span className={styles['button__spinner']} aria-hidden="true" /> : null}
      {children}
      {isPending ? <VisuallyHidden>{messages.button.pending}</VisuallyHidden> : null}
    </button>
  );
}

const isPlainLeftClick = (e: MouseEvent) => e.button === 0 && !e.metaKey && !e.ctrlKey && !e.shiftKey && !e.altKey;

/** Native `<a href>`: real links (open in new tab, copy) with client-side navigation on a plain click. */
export function Link({ to, children, isExternal, variant = 'inline', testId }: LinkProps) {
  const { navigate } = useUiEnvironment();
  return (
    <a
      href={to}
      className={cx(styles.link, variant === 'standalone' && styles['link--standalone'])}
      data-testid={testId}
      {...(isExternal ? { rel: 'noopener noreferrer' } : {})}
      onClick={(event) => {
        if (isExternal || !isPlainLeftClick(event)) return;
        event.preventDefault();
        navigate(to);
      }}
    >
      {children}
    </a>
  );
}
