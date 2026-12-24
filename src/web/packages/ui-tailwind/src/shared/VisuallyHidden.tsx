import type { ReactNode } from 'react';
import styles from './shared.module.css';

export function VisuallyHidden({ children }: { children: ReactNode }) {
  return <span className={styles['visually-hidden']}>{children}</span>;
}
