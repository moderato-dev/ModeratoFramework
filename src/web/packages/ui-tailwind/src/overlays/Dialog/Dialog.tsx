import { useUiEnvironment, type DialogProps } from '@moderato-dev/ui-contracts';
import { useEffect, useId, useRef } from 'react';
import styles from '../overlays.module.css';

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
    if (!dialog) {
      return;
    }
    if (isOpen && !dialog.open) {
      dialog.showModal();
    }
    if (!isOpen && dialog.open) {
      dialog.close();
    }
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
        if (isDismissable) {
          onOpenChange(false);
        }
      }}
      onClose={() => {
        if (isOpen) {
          onOpenChange(false);
        }
      }}
      onClick={(event) => {
        if (isDismissable && event.target === ref.current) {
          onOpenChange(false);
        }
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
