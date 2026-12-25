import type { SectionLayoutProps } from '@moderato-dev/ui-contracts';
import { cx } from '../../shared/shared.js';
import styles from '../layout.module.css';
import { SectionLink } from './SectionLink.js';

/** Which part a narrow screen shows is decided in CSS (container query): both are always in the page. */
export function SectionLayout({
  label,
  items,
  currentId,
  listTo,
  children,
  testId,
}: SectionLayoutProps) {
  const testIdOf = (part: string) => (testId ? { testId: `${testId}-${part}` } : {});
  return (
    <div className={styles['section-layout']} data-testid={testId}>
      <div
        className={cx(
          styles['section-layout__columns'],
          currentId !== undefined && styles['section-layout__columns--open'],
        )}
      >
        <nav aria-label={label} className={styles['section-layout__list']}>
          <ul>
            {items.map(({ id, label: name, description, to }) => (
              <li key={id}>
                <SectionLink
                  to={to}
                  isCurrent={id === currentId}
                  className={styles['section-layout__item']}
                  {...testIdOf(id)}
                >
                  <span className={styles['section-layout__name']}>{name}</span>
                  {description ? (
                    <span className={styles['section-layout__description']}>{description}</span>
                  ) : null}
                </SectionLink>
              </li>
            ))}
          </ul>
        </nav>
        <div className={styles['section-layout__section']}>
          {currentId === undefined ? null : (
            <SectionLink
              to={listTo}
              className={styles['section-layout__back']}
              {...testIdOf('back')}
            >
              {label}
            </SectionLink>
          )}
          {children}
        </div>
      </div>
    </div>
  );
}
