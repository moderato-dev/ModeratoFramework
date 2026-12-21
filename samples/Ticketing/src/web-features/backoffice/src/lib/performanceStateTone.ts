import type { Tone } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/model';

export const performanceStateTone: Record<Model.PerformanceListItem['state'], Tone> = {
  Draft: 'neutral',
  OnSale: 'success',
  Cancelled: 'warning',
  Completed: 'info',
};
