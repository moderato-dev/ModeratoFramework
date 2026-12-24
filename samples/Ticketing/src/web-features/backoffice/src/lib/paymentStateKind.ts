import type { Tone } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/model';

export const paymentStateTone: Record<Model.PaymentListItem['state'], Tone> = {
  Pending: 'warning',
  Succeeded: 'success',
  Failed: 'danger',
  Cancelled: 'neutral',
  Refunded: 'info',
};
