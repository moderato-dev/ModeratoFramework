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
      // Focus on the click, not on the press: leaving a field can show or clear its error,
      // which moves this button from under the pointer and loses the click.
      onMouseDown={(event) => {
        event.preventDefault();
      }}
      onClick={(event) => {
        // Not a pointer (0): Enter in a field clicks the submit button too, and keeps its focus.
        if (event.detail > 0) {
          event.currentTarget.focus();
        }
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
