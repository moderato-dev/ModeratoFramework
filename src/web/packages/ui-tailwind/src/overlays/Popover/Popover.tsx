import type { PopoverProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import actionStyles from '../../actions/actions.module.css';
import styles from '../overlays.module.css';
import { cx } from '../../shared/shared.js';

/** Native popover API (`popover` + `popovertarget`): light dismiss, top layer, anchored with CSS anchor positioning. */
export function Popover({ trigger, triggerLabel, children, testId }: PopoverProps) {
  const id = useId().replace(/:/g, '');
  return (
    <>
      <button
        type="button"
        className={cx(actionStyles.button, actionStyles['button--secondary'])}
        popoverTarget={id}
        aria-label={triggerLabel}
        data-testid={testId}
      >
        {trigger}
      </button>
      <div id={id} popover="auto" className={styles.popover}>
        {children}
      </div>
    </>
  );
}
