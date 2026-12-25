import type { BreadcrumbLevel, BreadcrumbProps } from '@moderato-dev/ui-contracts';
import { useState, type ReactNode } from 'react';
import { Button, Dialog, DialogTrigger, Popover } from 'react-aria-components';
import styles from './Breadcrumb.module.css';
import { LevelList } from './LevelList.js';

export interface LevelButtonProps extends Omit<BreadcrumbProps, 'levels' | 'testId'> {
  level: BreadcrumbLevel;
  isCurrent: boolean | undefined;
  testId: string | undefined;
  children: ReactNode;
}

/** The button of a level that opens the searchable list of its siblings. */
export function LevelButton({
  level,
  isCurrent,
  testId,
  onSearch,
  children,
  ...list
}: LevelButtonProps) {
  const [isOpen, setIsOpen] = useState(false);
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
        {children} <span aria-hidden="true">▾</span>
      </Button>
      <Popover className={styles.list} placement="bottom start">
        <Dialog aria-label={level.kind} className={styles['list__dialog']}>
          <LevelList {...list} level={level} testId={testId} onSearch={onSearch} />
        </Dialog>
      </Popover>
    </DialogTrigger>
  );
}
