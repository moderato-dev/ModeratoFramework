import { useTranslation } from '@moderato-dev/i18n';
import type { StatusKind } from '@moderato-dev/ui-contracts';
import { StatusBadge } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/payments';

type State = Model.PaymentListItem['state'];

// Typed `Record`: a new API state without a colour does not compile.
const kinds: Record<State, StatusKind> = {
  Pending: 'waiting',
  Succeeded: 'done',
  Failed: 'failed',
  Cancelled: 'inactive',
  Refunded: 'inactive',
};

export function PaymentStateBadge({ state }: { state: State }) {
  const { t } = useTranslation('backoffice');

  return (
    <StatusBadge kind={kinds[state]} testId={`payment-status-${state}`}>
      {t(`payments.state.${state}`)}
    </StatusBadge>
  );
}
