import { CheckboxButton, CheckboxField } from 'react-aria-components';
import styles from '../data.module.css';

export function SelectionBox() {
  return (
    <CheckboxField slot="selection">
      <CheckboxButton className={styles['table__checkbox']}>
        {({ isSelected, isIndeterminate }) => (
          <span aria-hidden="true">{isIndeterminate ? '–' : isSelected ? '✓' : ''}</span>
        )}
      </CheckboxButton>
    </CheckboxField>
  );
}
