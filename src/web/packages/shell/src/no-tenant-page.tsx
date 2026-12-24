import { Button, EmptyState } from '@moderato-dev/ui-contracts/components';
import { useShell } from './context.js';
import { useAuth } from './use-auth.js';

/** Instead of the app: the signed-in user belongs to no organisation, so no page would work. */
export function NoTenantPage() {
  const { logout } = useAuth();
  const text = useShell().messages.noTenant;
  return (
    <main>
      <EmptyState
        testId="no-tenant"
        title={text.title}
        description={text.body}
        action={
          <Button testId="no-tenant-sign-out" onPress={logout}>
            {text.signOut}
          </Button>
        }
      />
    </main>
  );
}
