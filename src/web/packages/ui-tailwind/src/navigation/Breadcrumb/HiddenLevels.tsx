import {
  useUiEnvironment,
  type BreadcrumbLevel,
  type BreadcrumbProps,
} from '@moderato-dev/ui-contracts';
import { Button, Dialog, DialogTrigger, Popover } from 'react-aria-components';
import styles from './Breadcrumb.module.css';
import { BreadcrumbItem } from './BreadcrumbItem.js';

export interface HiddenLevelsProps extends Omit<BreadcrumbProps, 'levels'> {
  levels: readonly BreadcrumbLevel[];
}

/** On a small screen: the levels in between behind one button, each with its own list. */
export function HiddenLevels({ levels, testId, ...list }: HiddenLevelsProps) {
  const texts = useUiEnvironment().messages.breadcrumb;
  return (
    <DialogTrigger>
      <Button
        className={styles['breadcrumb__button']}
        aria-label={texts.more}
        data-testid={testId && `${testId}-more`}
      >
        <span aria-hidden="true">…</span>
      </Button>
      <Popover className={styles.list} placement="bottom start">
        <Dialog aria-label={texts.more} className={styles['list__dialog']}>
          <ul className={styles['list__levels']}>
            {levels.map((level) => (
              <li key={level.id}>
                <BreadcrumbItem
                  {...list}
                  level={level}
                  {...(testId ? { testId: `${testId}-more-${level.id}` } : {})}
                />
              </li>
            ))}
          </ul>
        </Dialog>
      </Popover>
    </DialogTrigger>
  );
}
