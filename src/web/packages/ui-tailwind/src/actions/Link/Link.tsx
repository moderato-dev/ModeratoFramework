import type { LinkProps } from '@moderato-dev/ui-contracts';
import styles from '../actions.module.css';
import { cx } from '../../shared/shared.js';
import { useLinkClick } from '../../shared/useLinkClick.js';

/** Native `<a href>`: real links (open in new tab, copy) with client-side navigation on a plain click. */
export function Link({ to, children, isExternal, variant = 'inline', testId }: LinkProps) {
  const navigateInApp = useLinkClick(to);
  return (
    <a
      href={to}
      className={cx(styles.link, variant === 'standalone' && styles['link--standalone'])}
      data-testid={testId}
      {...(isExternal ? { rel: 'noopener noreferrer' } : { onClick: navigateInApp })}
    >
      {children}
    </a>
  );
}
