import type { LinkProps } from '@moderato-dev/ui-contracts';
import styles from '../actions.module.css';
import { cx } from '../../shared/shared.js';
import { useAppLink } from '../../shared/useAppLink.js';

/** Native `<a href>`: real links (open in new tab, copy) with client-side navigation on a plain click. */
export function Link({ to, children, isExternal, variant = 'inline', testId }: LinkProps) {
  const appLink = useAppLink(to);
  return (
    <a
      className={cx(styles.link, variant === 'standalone' && styles['link--standalone'])}
      data-testid={testId}
      {...(isExternal ? { href: to, rel: 'noopener noreferrer' } : appLink)}
    >
      {children}
    </a>
  );
}
