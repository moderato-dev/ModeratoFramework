import type { SidePanelProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import { Dialog, Modal, ModalOverlay } from 'react-aria-components';
import { cx } from '../../shared/shared.js';
import styles from '../overlays.module.css';
import { PanelContent } from './PanelContent.js';

/** Modal: React Aria's Modal at the end of the screen; focus trap, Escape, click outside, focus back to the opener. */
export function ModalPanel({ main, isOpen, ...content }: Omit<SidePanelProps, 'isModal'>) {
  const titleId = useId();
  return (
    <>
      {main}
      <ModalOverlay
        isOpen={isOpen}
        onOpenChange={content.onOpenChange}
        isDismissable
        className={styles['side-panel-backdrop']}
      >
        <Modal className={cx(styles['side-panel'], styles['side-panel--modal'])}>
          <Dialog
            aria-labelledby={titleId}
            className={styles['side-panel__dialog']}
            data-testid={content.testId}
          >
            <PanelContent {...content} titleId={titleId} />
          </Dialog>
        </Modal>
      </ModalOverlay>
    </>
  );
}
