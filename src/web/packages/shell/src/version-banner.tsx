import { useSyncExternalStore } from 'react';
import { useShell } from './context.js';
import { RefreshAlert } from './refresh-alert.js';

/**
 * "A new version is available" with a refresh action, once the API runs another version than this build (ADR-0046).
 * It does not interrupt: the user can save first; a refresh with unsaved changes still meets `UnsavedChangesGuard`.
 */
export function NewVersionBanner() {
  const { messages, version } = useShell();
  const isNewVersionAvailable = useSyncExternalStore(
    version.subscribe,
    version.isNewVersionAvailable,
  );
  if (!isNewVersionAvailable) {
    return null;
  }
  return (
    <RefreshAlert testId="new-version" tone="info" title={messages.newVersion.title}>
      {messages.newVersion.body}
    </RefreshAlert>
  );
}
