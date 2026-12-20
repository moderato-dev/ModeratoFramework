import {
  useUiEnvironment,
  type CardProps,
  type EmptyStateProps,
  type GridProps,
  type HeadingProps,
  type PageHeaderProps,
  type StackProps,
  type TextProps,
} from '@moderato-dev/ui-contracts';
import { useId } from 'react';
import { Link } from './actions.js';
import styles from './layout.module.css';
import { cx } from './shared.js';

export function Stack({ children, direction = 'column', gap = 'md', align, justify, wrap, testId }: StackProps) {
  return (
    <div
      className={cx(
        styles.stack,
        direction === 'row' && styles['stack--row'],
        wrap && styles['stack--wrap'],
        styles[`gap--${gap}`],
        align && styles[`align--${align}`],
        justify && styles[`justify--${justify}`],
      )}
      data-testid={testId}
    >
      {children}
    </div>
  );
}

export function Grid({ children, minColumnWidth = 'md', gap = 'md', testId }: GridProps) {
  return (
    <div className={cx(styles.grid, styles[`grid--${minColumnWidth}`], styles[`gap--${gap}`])} data-testid={testId}>
      {children}
    </div>
  );
}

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

export function Heading({ level, children, testId }: HeadingProps) {
  const H = `h${String(level)}` as 'h1';
  return (
    <H className={styles[`heading--${String(level)}`]} data-testid={testId}>
      {children}
    </H>
  );
}

export function Text({ children, tone = 'default', size = 'md', weight = 'regular', testId }: TextProps) {
  return (
    <p
      className={cx(
        tone !== 'default' && styles[`text--${tone}`],
        size !== 'md' && styles[`text--${size}`],
        weight === 'bold' && styles['text--bold'],
      )}
      data-testid={testId}
    >
      {children}
    </p>
  );
}

export function EmptyState({ title, description, action, testId }: EmptyStateProps) {
  return (
    <div className={styles['empty-state']} data-testid={testId}>
      <p className={styles['empty-state__title']}>{title}</p>
      {description ? <p className={styles['empty-state__description']}>{description}</p> : null}
      {action}
    </div>
  );
}

/** The page's `h1`, with breadcrumbs in a labelled `<nav>`; the last crumb is the current page. */
export function PageHeader({ title, description, actions, breadcrumbs, testId }: PageHeaderProps) {
  const { messages } = useUiEnvironment();
  return (
    <header className={styles['page-header']} data-testid={testId}>
      {breadcrumbs && breadcrumbs.length > 0 ? (
        <nav aria-label={messages.breadcrumbs.label}>
          <ol className={styles['breadcrumbs__list']}>
            {breadcrumbs.map((crumb, i) => (
              <li key={`${crumb.label}-${String(i)}`} className={styles['breadcrumbs__item']}>
                {crumb.to && i < breadcrumbs.length - 1 ? (
                  <Link to={crumb.to}>{crumb.label}</Link>
                ) : (
                  <span aria-current={i === breadcrumbs.length - 1 ? 'page' : undefined}>{crumb.label}</span>
                )}
              </li>
            ))}
          </ol>
        </nav>
      ) : null}
      <div className={styles['page-header__row']}>
        <h1 className={styles['heading--1']}>{title}</h1>
        {actions ? <div className={styles['page-header__actions']}>{actions}</div> : null}
      </div>
      {description ? <p className={styles['page-header__description']}>{description}</p> : null}
    </header>
  );
}
