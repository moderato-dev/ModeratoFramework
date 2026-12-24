import type { ReactNode } from 'react';
import styles from './shared.module.css';

/** Wide content scrolls inside the text, by keyboard too. */
export function ScrollBox({ label, children }: { label: string | undefined; children: ReactNode }) {
  return (
    // eslint-disable-next-line jsx-a11y/no-noninteractive-tabindex -- WCAG 2.1.1: Safari scrolls by keyboard only what has the focus
    <div className={styles['scroll-box']} role="group" aria-label={label} tabIndex={0}>
      {children}
    </div>
  );
}
