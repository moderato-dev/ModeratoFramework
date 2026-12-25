import { Spinner } from '@moderato-dev/ui-contracts/components';
import { CatchBoundary, type AsyncRouteComponent } from '@tanstack/react-router';
import { Suspense } from 'react';
import { useShell } from './context.js';
import { RouteProblem } from './route-problem.js';

/** A card a module adds to the account page: the module exports it, the app lists it in `accountPage([...])`. */
export interface AccountSection {
  /** Stable name, unique on the page. */
  id: string;
  /** `lazyPage(() => import('./account/OrdersCard.js'), 'OrdersCard')`; it shows its own card and title. */
  component: AsyncRouteComponent<object>;
}

/** For an account page: the cards other modules add, in this order. One that fails to load leaves the rest. */
export function AccountSections({ sections }: { sections: readonly AccountSection[] }) {
  const { messages } = useShell();
  return sections.map(({ id, component: Section }) => (
    <CatchBoundary key={id} getResetKey={() => id} errorComponent={RouteProblem}>
      <Suspense fallback={<Spinner label={messages.loading} />}>
        <Section />
      </Suspense>
    </CatchBoundary>
  ));
}
