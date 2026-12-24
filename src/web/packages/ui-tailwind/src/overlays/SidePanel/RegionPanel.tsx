import type { SidePanelProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import styles from '../overlays.module.css';
import { PanelContent } from './PanelContent.js';
import { usePanelFocus } from './usePanelFocus.js';

/** Not modal: a named region beside `main`; no focus trap. */
export function RegionPanel({ main, isOpen, ...content }: Omit<SidePanelProps, 'isModal'>) {
  const titleId = useId();
  const { panelRef, mainRef } = usePanelFocus(isOpen);
  return (
    <div className={styles['side-panel-layout']}>
      <div ref={mainRef} tabIndex={-1} className={styles['side-panel-layout__main']}>
        {main}
      </div>
      {isOpen ? (
        // Escape is an extra beside the close button.
        // eslint-disable-next-line jsx-a11y/no-noninteractive-element-interactions
        <section
          ref={panelRef}
          tabIndex={-1}
          aria-labelledby={titleId}
          className={styles['side-panel']}
          data-testid={content.testId}
          onKeyDown={(event) => {
            // `contains`: a list or menu of the panel that is drawn elsewhere closes itself.
            if (event.key === 'Escape' && event.currentTarget.contains(event.target as Node)) {
              content.onOpenChange(false);
            }
          }}
        >
          <PanelContent {...content} titleId={titleId} />
        </section>
      ) : null}
    </div>
  );
}
