import { lazy, Suspense } from 'react';
import { useIsPlatformAdmin } from '../lib/useIsPlatformAdmin.js';

// Loaded for a platform administrator only: the combobox is too large for everybody's first load.
const TenantCombobox = lazy(async () => ({
  default: (await import('./TenantCombobox.js')).TenantCombobox,
}));

/** For the app's layout: a platform administrator goes to another tenant without signing out; nothing for others. */
export function TenantSwitcher() {
  return useIsPlatformAdmin() ? (
    <Suspense>
      <TenantCombobox />
    </Suspense>
  ) : null;
}
