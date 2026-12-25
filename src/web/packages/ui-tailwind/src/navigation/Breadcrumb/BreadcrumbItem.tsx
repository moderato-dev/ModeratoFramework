import type { BreadcrumbLevel, BreadcrumbProps } from '@moderato-dev/ui-contracts';
import { lazy, Suspense } from 'react';
import { Link } from '../../actions/Link/Link.js';
import { VisuallyHidden } from '../../shared/VisuallyHidden.js';
import styles from './Breadcrumb.module.css';

// Loaded for a level with a list only: the popover and its menu are too large for everybody's first load.
const LevelButton = lazy(async () => ({ default: (await import('./LevelButton.js')).LevelButton }));

export interface BreadcrumbItemProps extends Omit<BreadcrumbProps, 'levels'> {
  level: BreadcrumbLevel;
  isCurrent?: boolean;
}

/** One level: a link, or a button that opens the searchable list of its siblings. */
export function BreadcrumbItem({ level, isCurrent, testId, ...list }: BreadcrumbItemProps) {
  const text = (
    <>
      <VisuallyHidden>{level.kind}:</VisuallyHidden>{' '}
      <span className={styles['breadcrumb__name']}>{level.label}</span>{' '}
      {level.status ? <span className={styles['breadcrumb__status']}>{level.status}</span> : null}
    </>
  );
  if (level.href !== undefined) {
    return (
      <span
        className={styles['breadcrumb__link']}
        {...(isCurrent ? { 'aria-current': 'page' } : {})}
      >
        <Link to={level.href} variant="standalone" isExternal {...(testId ? { testId } : {})}>
          {text}
        </Link>
      </span>
    );
  }
  return (
    <Suspense fallback={<span className={styles['breadcrumb__button']}>{text}</span>}>
      <LevelButton {...list} level={level} isCurrent={isCurrent} testId={testId}>
        {text}
      </LevelButton>
    </Suspense>
  );
}
