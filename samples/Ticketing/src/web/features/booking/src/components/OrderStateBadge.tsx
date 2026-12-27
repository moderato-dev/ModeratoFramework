import { useTranslation } from '@moderato-dev/i18n';
import type { StatusKind } from '@moderato-dev/ui-contracts';
import { StatusBadge } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/reservations';

type State = Model.OrderResponse['state'];

// Typed `Record`: a new API state without a colour does not compile.
const kinds: Record<State, StatusKind> = {
  Pending: 'waiting',
  AwaitingPayment: 'attention',
  Paid: 'done',
  Cancelled: 'inactive',
  Expired: 'inactive',
  Refunded: 'inactive',
};

export function OrderStateBadge({ state }: { state: State }) {
  const { t } = useTranslation('booking');

  return (
    <StatusBadge kind={kinds[state]} testId={`order-status-${state}`}>
      {t(`state.${state}`)}
    </StatusBadge>
  );
}
