import type { StatusKind } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/reservations';

export const orderStateKind: Record<Model.OrderResponse['state'], StatusKind> = {
  Pending: 'waiting',
  AwaitingPayment: 'attention',
  Paid: 'done',
  Cancelled: 'inactive',
  Expired: 'inactive',
  Refunded: 'inactive',
};
