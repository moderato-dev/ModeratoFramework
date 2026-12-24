import { Alert } from '@moderato-dev/ui-contracts/components';
import { useShell } from './context.js';
import { useAuth } from './use-auth.js';

/** Tells a signed-in user without a tenant why pages stay empty. Not blocking: a page outside every tenant still works. */
export function NoTenantBanner() {
  const { user } = useAuth();
  const text = useShell().messages.noTenant;
  if (!user.isTenantMissing) {
    return null;
  }
  return (
    <Alert testId="no-tenant" tone="warning" title={text.title} live="polite">
      {text.body}
    </Alert>
  );
}
