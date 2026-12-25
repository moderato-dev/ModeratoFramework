import { useUiEnvironment, type SidePanelProps } from '@moderato-dev/ui-contracts';
import type { KeyboardEvent } from 'react';
import styles from '../overlays.module.css';

// Escape in a Dialog or Popover inside the panel closes only that one.
function keepNestedEscape(event: KeyboardEvent<HTMLElement>): void {
  const isNested =
    event.target instanceof Element &&
    (event.target.closest('dialog, [popover]') !== null ||
      event.currentTarget.querySelector('[popover]:popover-open') !== null);
  if (event.key === 'Escape' && isNested) {
    event.stopPropagation();
  }
}

export function PanelContent({
  title,
  titleId,
  children,
  actions,
  onOpenChange,
  testId,
}: Pick<SidePanelProps, 'title' | 'children' | 'actions' | 'onOpenChange' | 'testId'> & {
  titleId: string;
}) {
  const { messages } = useUiEnvironment();
  return (
    // Not interactive itself: it only stops Escape of what is open inside it.
    // eslint-disable-next-line jsx-a11y/no-static-element-interactions
    <div className={styles['side-panel__body']} onKeyDown={keepNestedEscape}>
      <div className={styles['dialog__header']}>
        <h2 id={titleId} className={styles['dialog__title']} aria-live="polite">
          {title}
        </h2>
        <button
          type="button"
          className={styles['dialog__close']}
          aria-label={messages.dialog.close}
          data-testid={testId && `${testId}-close`}
          onClick={() => {
            onOpenChange(false);
          }}
        >
          <span aria-hidden="true">×</span>
        </button>
      </div>
      {children}
      {actions ? <div className={styles['dialog__actions']}>{actions}</div> : null}
    </div>
  );
}
