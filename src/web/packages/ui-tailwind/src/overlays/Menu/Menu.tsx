import type { MenuProps } from '@moderato-dev/ui-contracts';
import {
  Button as AriaButton,
  Menu as AriaMenu,
  MenuItem,
  MenuTrigger,
  Popover as AriaPopover,
} from 'react-aria-components';
import actionStyles from '../../actions/actions.module.css';
import styles from '../overlays.module.css';
import { cx } from '../../shared/shared.js';

/** React Aria Menu: `role=menu`, arrow keys, typeahead, focus management. */
export function Menu({ label, items, onAction, testId }: MenuProps) {
  return (
    <MenuTrigger>
      <AriaButton
        className={cx(actionStyles.button, actionStyles['button--secondary'])}
        data-testid={testId}
      >
        {label} <span aria-hidden="true">▾</span>
      </AriaButton>
      <AriaPopover className={styles['menu-popover']}>
        <AriaMenu
          className={styles.menu}
          items={items}
          onAction={(key) => {
            onAction(String(key));
          }}
          disabledKeys={items.filter((i) => i.isDisabled).map((i) => i.id)}
        >
          {(item: MenuProps['items'][number]) => (
            <MenuItem
              id={item.id}
              className={cx(
                styles['menu__item'],
                item.tone === 'danger' && styles['menu__item--danger'],
              )}
            >
              {item.label}
            </MenuItem>
          )}
        </AriaMenu>
      </AriaPopover>
    </MenuTrigger>
  );
}
