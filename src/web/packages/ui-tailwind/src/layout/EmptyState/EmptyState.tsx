import type { EmptyStateProps } from '@moderato-dev/ui-contracts';
import styles from '../layout.module.css';

export function EmptyState({ title, description, action, testId }: EmptyStateProps) {
  return (
    <div className={styles['empty-state']} data-testid={testId}>
      <p className={styles['empty-state__title']}>{title}</p>
      {description ? <p className={styles['empty-state__description']}>{description}</p> : null}
      {action}
    </div>
  );
}
