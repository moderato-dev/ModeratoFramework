import type { PopoverProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import actionStyles from '../../actions/actions.module.css';
import styles from '../overlays.module.css';
import { cx } from '../../shared/shared.js';

const watchPanel = (panel: HTMLDivElement) => {
  // Navigation inside the app does not reload the page: without this the panel stays open over the next page.
  const closeOnLink = (event: MouseEvent) => {
    if ((event.target as Element).closest('a[href]')) {
      panel.hidePopover();
    }
  };
  // Long text without a control inside: the keyboard can only scroll it when the panel takes the focus.
  const focusWhenLong = () => {
    if (panel.scrollHeight > panel.clientHeight) {
      panel.tabIndex = 0;
    } else {
      panel.removeAttribute('tabindex');
    }
  };
  panel.addEventListener('click', closeOnLink);
  panel.addEventListener('toggle', focusWhenLong);
  return () => {
    panel.removeEventListener('click', closeOnLink);
    panel.removeEventListener('toggle', focusWhenLong);
  };
};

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
      <div id={id} popover="auto" className={styles.popover} ref={watchPanel}>
        {children}
      </div>
    </>
  );
}
