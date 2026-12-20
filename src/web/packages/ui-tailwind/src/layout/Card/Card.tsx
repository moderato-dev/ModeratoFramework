import type { CardProps } from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import styles from '../layout.module.css';

/** A titled card is a labelled `<section>` (a region landmark); an untitled one a plain `<div>`. */
export function Card({ title, headingLevel = 2, children, actions, testId }: CardProps) {
  const titleId = useId();
  if (!title) {
    return (
      <div className={styles.card} data-testid={testId}>
        {children}
        {actions}
      </div>
    );
  }
  const H = `h${String(headingLevel)}` as 'h2' | 'h3' | 'h4';
  return (
    <section className={styles.card} aria-labelledby={titleId} data-testid={testId}>
      <div className={styles['card__header']}>
        <H id={titleId} className={styles['card__title']}>
          {title}
        </H>
        {actions}
      </div>
      {children}
    </section>
  );
}
