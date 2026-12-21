import { useUiEnvironment, type PageHeaderProps } from '@moderato-dev/ui-contracts';
import { Link } from '../../actions/Link/Link.js';
import styles from '../layout.module.css';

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
                  <span aria-current={i === breadcrumbs.length - 1 ? 'page' : undefined}>
                    {crumb.label}
                  </span>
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
