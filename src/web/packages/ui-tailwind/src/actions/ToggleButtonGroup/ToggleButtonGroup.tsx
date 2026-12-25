import type { ToggleButtonGroupProps } from '@moderato-dev/ui-contracts';
import { Toolbar } from 'react-aria-components';
import styles from '../actions.module.css';
import { useLastUsedButton } from './useLastUsedButton.js';

/** React Aria Toolbar: one tab stop, arrow keys between the buttons. */
export function ToggleButtonGroup({ children, testId, ...aria }: ToggleButtonGroupProps) {
  const lastUsedButton = useLastUsedButton();
  return (
    // Around the toolbar, which does not take these handlers.
    <div className={styles['button-group-frame']} {...lastUsedButton}>
      <Toolbar
        className={styles['button-group']}
        aria-label={aria['aria-label']}
        data-testid={testId}
      >
        {children}
      </Toolbar>
    </div>
  );
}
