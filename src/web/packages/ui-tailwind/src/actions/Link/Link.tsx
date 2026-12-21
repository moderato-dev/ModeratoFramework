import { useUiEnvironment, type LinkProps } from '@moderato-dev/ui-contracts';
import type { MouseEvent } from 'react';
import styles from '../actions.module.css';
import { cx } from '../../shared/shared.js';

const isPlainLeftClick = (e: MouseEvent) =>
  e.button === 0 && !e.metaKey && !e.ctrlKey && !e.shiftKey && !e.altKey;

/** Native `<a href>`: real links (open in new tab, copy) with client-side navigation on a plain click. */
export function Link({ to, children, isExternal, variant = 'inline', testId }: LinkProps) {
  const { navigate } = useUiEnvironment();
  return (
    <a
      href={to}
      className={cx(styles.link, variant === 'standalone' && styles['link--standalone'])}
      data-testid={testId}
      {...(isExternal ? { rel: 'noopener noreferrer' } : {})}
      onClick={(event) => {
        if (isExternal || !isPlainLeftClick(event)) {
          return;
        }
        event.preventDefault();
        navigate(to);
      }}
    >
      {children}
    </a>
  );
}
