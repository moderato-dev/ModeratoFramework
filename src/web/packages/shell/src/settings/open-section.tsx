import { Alert, Spinner } from '@moderato-dev/ui-contracts/components';
import { CatchBoundary } from '@tanstack/react-router';
import { Suspense } from 'react';
import { useShell } from '../context.js';
import { PageNotFound } from '../page-not-found.js';
import { RouteProblem } from '../route-problem.js';
import { isGranted } from '../routing.js';
import { usePermissions } from '../use-auth.js';
import type { SettingsSection } from './settings-section.js';

/** A section that fails to load leaves the list on the screen. */
export function OpenSection({ section }: { section: SettingsSection | undefined }) {
  const { messages } = useShell();
  const granted = usePermissions();
  if (!section) {
    return <PageNotFound />;
  }

  if (!isGranted(section.permission, granted)) {
    return (
      <Alert tone="danger" testId="settings-refused">
        {messages.error.forbidden}
      </Alert>
    );
  }

  const Section = section.component;
  return (
    <CatchBoundary getResetKey={() => section.id} errorComponent={RouteProblem}>
      <Suspense fallback={<Spinner label={messages.loading} />}>
        <Section />
      </Suspense>
    </CatchBoundary>
  );
}
