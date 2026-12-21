import type { Tone } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/model';

/** The badge tone per performance state (performances, performance). */
export const performanceStateTone: Record<Model.PerformanceListItem['state'], Tone> = {
  Draft: 'neutral',
  OnSale: 'success',
  Cancelled: 'warning',
  Completed: 'info',
};
