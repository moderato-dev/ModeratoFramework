import { useUiEnvironment, type BreadcrumbProps } from '@moderato-dev/ui-contracts';
import styles from './Breadcrumb.module.css';
import { cx } from '../../shared/shared.js';
import { BreadcrumbItem } from './BreadcrumbItem.js';
import { HiddenLevels } from './HiddenLevels.js';

// More levels need more room before they all show; the width of the breadcrumb decides, not that of the window.
const manyLevels = 4;

/** Native `nav` and `ol`; a container query hides the levels in between, a React Aria popover holds each list. */
export function Breadcrumb({ levels, testId, ...list }: BreadcrumbProps) {
  const { messages } = useUiEnvironment();
  const between = levels.slice(1, -1);
  return (
    <nav aria-label={messages.breadcrumb.label} className={styles.breadcrumb} data-testid={testId}>
      <ol
        className={cx(
          styles['breadcrumb__levels'],
          levels.length >= manyLevels && styles['breadcrumb__levels--many'],
        )}
      >
        {levels.map((level, index) => (
          <li
            key={level.id}
            className={cx(
              styles['breadcrumb__level'],
              between.includes(level) && styles['breadcrumb__level--between'],
            )}
          >
            <BreadcrumbItem
              {...list}
              level={level}
              isCurrent={index === levels.length - 1}
              {...(testId ? { testId: `${testId}-${level.id}` } : {})}
            />
          </li>
        ))}
        {between.length > 0 ? (
          <li className={cx(styles['breadcrumb__level'], styles['breadcrumb__level--more'])}>
            <HiddenLevels {...list} levels={between} {...(testId ? { testId } : {})} />
          </li>
        ) : null}
      </ol>
    </nav>
  );
}
