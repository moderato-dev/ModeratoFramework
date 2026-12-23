import { useUiEnvironment, type ButtonProps } from '@moderato-dev/ui-contracts';
import styles from '../actions.module.css';
import { VisuallyHidden } from '../../shared/VisuallyHidden.js';
import { cx } from '../../shared/shared.js';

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
      className={cx(
        styles.button,
        styles[`button--${variant}`],
        size === 'sm' && styles['button--sm'],
      )}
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
