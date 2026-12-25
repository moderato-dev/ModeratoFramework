import type { ToggleButtonProps } from '@moderato-dev/ui-contracts';
import styles from '../actions.module.css';
import { cx } from '../../shared/shared.js';

/** Native `<button aria-pressed>`. */
export function ToggleButton({
  children,
  isSelected,
  onChange,
  size = 'md',
  isDisabled,
  testId,
  ...aria
}: ToggleButtonProps) {
  return (
    <button
      type="button"
      className={cx(
        styles.button,
        styles['button--secondary'],
        styles['button--toggle'],
        size === 'sm' && styles['button--sm'],
      )}
      aria-pressed={isSelected}
      aria-label={aria['aria-label']}
      disabled={isDisabled}
      data-testid={testId}
      onClick={() => {
        onChange(!isSelected);
      }}
    >
      {children}
    </button>
  );
}
