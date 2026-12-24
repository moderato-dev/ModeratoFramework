import { Alert, Button } from '@moderato-dev/ui-contracts/components';
import { useSyncExternalStore } from 'react';
import { useShell } from './context.js';
import type { AppVersionWatch } from './version.js';

/**
 * "A new version is available" with a refresh action, once the API runs another version than this build (ADR-0046).
 * It does not interrupt: the user can save first; a refresh with unsaved changes still meets `UnsavedChangesGuard`.
 */
export function NewVersionBanner({
  watch,
  refreshApp,
}: {
  watch: AppVersionWatch;
  refreshApp: () => void;
}) {
  const isNewVersionAvailable = useSyncExternalStore(watch.subscribe, watch.isNewVersionAvailable);
  const text = useShell().messages.newVersion;
  if (!isNewVersionAvailable) {
    return null;
  }
  return (
    <Alert
      testId="new-version"
      tone="info"
      title={text.title}
      actions={
        <Button testId="new-version-refresh" onPress={refreshApp}>
          {text.refresh}
        </Button>
      }
    >
      {text.body}
    </Alert>
  );
}
