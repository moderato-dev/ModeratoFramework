import type { BreadcrumbLevel, BreadcrumbProps } from '@moderato-dev/ui-contracts';
import { useState } from 'react';
import { Button, Dialog, DialogTrigger, Popover } from 'react-aria-components';
import { Link } from '../../actions/Link/Link.js';
import { VisuallyHidden } from '../../shared/VisuallyHidden.js';
import styles from './Breadcrumb.module.css';
import { LevelList } from './LevelList.js';

export interface BreadcrumbItemProps extends Omit<BreadcrumbProps, 'levels'> {
  level: BreadcrumbLevel;
  isCurrent?: boolean;
}

/** One level: a link, or a button that opens the searchable list of its siblings. */
export function BreadcrumbItem({
  level,
  isCurrent,
  testId,
  onSearch,
  ...list
}: BreadcrumbItemProps) {
  const [isOpen, setIsOpen] = useState(false);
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
    <DialogTrigger
      isOpen={isOpen}
      onOpenChange={(open) => {
        setIsOpen(open);
        if (open) {
          onSearch?.(level.id, '');
        }
      }}
    >
      <Button
        className={styles['breadcrumb__button']}
        data-testid={testId}
        {...(isCurrent ? { 'aria-current': 'page' } : {})}
      >
        {text} <span aria-hidden="true">▾</span>
      </Button>
      <Popover className={styles.list} placement="bottom start">
        <Dialog aria-label={level.kind} className={styles['list__dialog']}>
          <LevelList {...list} level={level} testId={testId} onSearch={onSearch} />
        </Dialog>
      </Popover>
    </DialogTrigger>
  );
}
