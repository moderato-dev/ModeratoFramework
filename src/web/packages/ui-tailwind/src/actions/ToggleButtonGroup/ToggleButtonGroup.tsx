import type { ToggleButtonGroupProps } from '@moderato-dev/ui-contracts';
import { Toolbar } from 'react-aria-components';
import styles from '../actions.module.css';

/** React Aria Toolbar: one tab stop, arrow keys between the buttons. */
export function ToggleButtonGroup({ children, testId, ...aria }: ToggleButtonGroupProps) {
  return (
    <Toolbar
      className={styles['button-group']}
      aria-label={aria['aria-label']}
      data-testid={testId}
    >
      {children}
    </Toolbar>
  );
}
