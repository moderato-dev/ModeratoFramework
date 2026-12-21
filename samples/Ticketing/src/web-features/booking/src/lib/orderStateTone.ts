import type { Tone } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/model';

/** The badge tone per order state (order page, my orders). */
export const orderStateTone: Record<Model.OrderResponse['state'], Tone> = {
  Pending: 'info',
  AwaitingPayment: 'warning',
  Paid: 'success',
  Cancelled: 'neutral',
  Expired: 'neutral',
  Refunded: 'neutral',
};
