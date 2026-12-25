import type { ReactNode } from 'react';
import { useAppLink } from '../../shared/useAppLink.js';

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
  const appLink = useAppLink(to);
  return (
    <a
      className={className}
      data-testid={testId}
      {...appLink}
      {...(isCurrent ? { 'aria-current': 'page' } : {})}
    >
      {children}
    </a>
  );
}
