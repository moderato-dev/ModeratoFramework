import { lazy, type ReactNode, Suspense } from 'react';
import { useIsPlatformAdmin } from '../lib/useIsPlatformAdmin.js';

const TenantChooserSection = lazy(async () => ({
  default: (await import('./TenantChooserSection.js')).TenantChooserSection,
}));

/** The app root: a platform administrator chooses a tenant, everybody else sees `children`, the app's start page. */
export function TenantChooser({ children }: { children: ReactNode }) {
  return useIsPlatformAdmin() ? (
    <Suspense>
      <TenantChooserSection />
    </Suspense>
  ) : (
    children
  );
}
