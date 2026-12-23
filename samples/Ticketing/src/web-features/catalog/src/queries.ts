import type { ListQuery } from '@moderato-dev/shell';
import { findPerformancesQuery } from '@ticketing/api/catalog';

export const findPerformancesOnSale = ({ page, pageSize }: ListQuery) =>
  findPerformancesQuery({ state: 'OnSale', page, pageSize });
