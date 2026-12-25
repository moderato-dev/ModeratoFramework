import type { ReactNode } from 'react';
import { ScrollBox } from './ScrollBox.js';
import styles from './shared.module.css';

export function CodeBlock({ label, children }: { label?: string; children: ReactNode }) {
  return (
    <ScrollBox label={label}>
      <pre className={styles.code}>
        <code>{children}</code>
      </pre>
    </ScrollBox>
  );
}
