import type { ReactNode } from 'react';
import { useLinkClick } from '../../shared/useLinkClick.js';

export function SectionLink({
  to,
  isCurrent = false,
  className,
  children,
  testId,
}: {
  to: string;
  isCurrent?: boolean;
  className: string | undefined;
  children: ReactNode;
  testId?: string;
}) {
  const onClick = useLinkClick(to);
  return (
    <a
      href={to}
      className={className}
      data-testid={testId}
      onClick={onClick}
      {...(isCurrent ? { 'aria-current': 'page' } : {})}
    >
      {children}
    </a>
  );
}
