import { Link } from '@moderato-dev/ui-contracts/components';
import type { JSX } from 'react';
import type { ExtraProps } from 'react-markdown';
import { isAppPath } from './safe-url.js';

/** The app's own `Link`; a link without a safe address keeps its text only. */
export function MarkdownLink({ id, href, children }: JSX.IntrinsicElements['a'] & ExtraProps) {
  if (!href) {
    return children;
  }
  const link = (
    <Link to={href} isExternal={!isAppPath(href)}>
      {children}
    </Link>
  );
  // A footnote jumps back to its number by this id.
  return id ? <span id={id}>{link}</span> : link;
}
