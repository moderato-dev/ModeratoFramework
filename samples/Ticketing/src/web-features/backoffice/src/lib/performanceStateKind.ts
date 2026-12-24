import type { StatusKind } from '@moderato-dev/ui-contracts';
import type * as Model from '@ticketing/api/catalog';

export const performanceStateKind: Record<Model.PerformanceListItem['state'], StatusKind> = {
  Draft: 'draft',
  OnSale: 'active',
  Cancelled: 'inactive',
  Completed: 'done',
};
