import { useTranslation } from '@moderato-dev/i18n';
import type { StatusKind } from '@moderato-dev/ui-contracts';
import { StatusBadge } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/catalog';

type State = Model.PerformanceListItem['state'];

// Typed `Record`: a new API state without a colour does not compile.
const kinds: Record<State, StatusKind> = {
  Draft: 'draft',
  OnSale: 'active',
  Cancelled: 'inactive',
  Completed: 'done',
};

export function PerformanceStateBadge({ state }: { state: State }) {
  const { t } = useTranslation('backoffice');

  return (
    <StatusBadge kind={kinds[state]} testId={`performance-status-${state}`}>
      {t(`state.${state}`)}
    </StatusBadge>
  );
}
