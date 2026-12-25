import type { DescriptionListProps } from '@moderato-dev/ui-contracts';
import styles from '../data.module.css';

/** Native `<dl>`. */
export function DescriptionList({ items, testId }: DescriptionListProps) {
  return (
    <dl className={styles['description-list']} data-testid={testId}>
      {items.map((item) => (
        <div key={item.term} style={{ display: 'contents' }}>
          <dt className={styles['description-list__term']}>{item.term}</dt>
          <dd className={styles['description-list__value']}>{item.description}</dd>
        </div>
      ))}
    </dl>
  );
}
