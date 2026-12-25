import type { StatusKind } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/payments';

export const paymentStateKind: Record<Model.PaymentListItem['state'], StatusKind> = {
  Pending: 'waiting',
  Succeeded: 'done',
  Failed: 'failed',
  Cancelled: 'inactive',
  Refunded: 'inactive',
};
