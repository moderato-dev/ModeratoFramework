import { useUiEnvironment, type DialogProps, type MenuProps, type PopoverProps } from '@moderato-dev/ui-contracts';
import { useEffect, useId, useRef } from 'react';
import {
  Button as AriaButton,
  Menu as AriaMenu,
  MenuItem,
  MenuTrigger,
  Popover as AriaPopover,
} from 'react-aria-components';
import actionStyles from './actions.module.css';
import styles from './overlays.module.css';
import { cx } from './shared.js';

/** Native modal `<dialog>`: top layer, focus trap, inert page, Escape; focus returns to the opener. */
export function Dialog({
  isOpen,
  onOpenChange,
  title,
  children,
  actions,
  role = 'dialog',
  isDismissable = true,
  testId,
}: DialogProps) {
  const { messages } = useUiEnvironment();
  const ref = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) return;
    if (isOpen && !dialog.open) dialog.showModal();
    if (!isOpen && dialog.open) dialog.close();
  }, [isOpen]);
  return (
    // A backdrop click is a pointer convenience; Escape (the cancel event) is its keyboard equivalent.
    // eslint-disable-next-line jsx-a11y/click-events-have-key-events, jsx-a11y/no-noninteractive-element-interactions
    <dialog
      ref={ref}
      className={styles.dialog}
      role={role === 'alertdialog' ? 'alertdialog' : undefined}
      aria-modal="true"
      aria-labelledby={titleId}
      data-testid={testId}
      onCancel={(event) => {
        event.preventDefault();
        if (isDismissable) onOpenChange(false);
      }}
      onClose={() => {
        if (isOpen) onOpenChange(false);
      }}
      onClick={(event) => {
        if (isDismissable && event.target === ref.current) onOpenChange(false);
      }}
    >
      {isOpen ? (
        <div className={styles['dialog__body']}>
          <div className={styles['dialog__header']}>
            <h2 id={titleId} className={styles['dialog__title']}>
              {title}
            </h2>
            {isDismissable ? (
              <button
                type="button"
                className={styles['dialog__close']}
                aria-label={messages.dialog.close}
                onClick={() => {
                  onOpenChange(false);
                }}
              >
                <span aria-hidden="true">×</span>
              </button>
            ) : null}
          </div>
          {children}
          {actions ? <div className={styles['dialog__actions']}>{actions}</div> : null}
        </div>
      ) : null}
    </dialog>
  );
}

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

/** React Aria Menu: `role=menu`, arrow keys, typeahead, focus management. */
export function Menu({ label, items, onAction, testId }: MenuProps) {
  return (
    <MenuTrigger>
      <AriaButton className={cx(actionStyles.button, actionStyles['button--secondary'])} data-testid={testId}>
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
              className={cx(styles['menu__item'], item.tone === 'danger' && styles['menu__item--danger'])}
            >
              {item.label}
            </MenuItem>
          )}
        </AriaMenu>
      </AriaPopover>
    </MenuTrigger>
  );
}
