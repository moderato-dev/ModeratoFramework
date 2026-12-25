import { maxPageSize, sortDirectionOf } from '@moderato-dev/api';
import type { ListQuery } from '@moderato-dev/shell';
import type * as Model from '@ticketing/api/catalog';
import { findPerformancesQuery, listHallsQuery } from '@ticketing/api/catalog';
import { findPaymentsQuery } from '@ticketing/api/payments';
import { findDiscountCodesQuery } from '@ticketing/api/reservations';

export const listHalls = ({
  page,
  pageSize,
  q,
  sort,
  direction,
}: ListQuery & { sort: Model.HallSort }) =>
  listHallsQuery({
    Page: page,
    PageSize: pageSize,
    Sort: sort,
    Direction: sortDirectionOf(direction),
    ...(q ? { Search: q } : {}),
  });

export const allHalls = listHallsQuery({ Page: 1, PageSize: maxPageSize });

export const findPerformances = ({
  page,
  pageSize,
  state,
}: ListQuery & { state?: Model.PerformanceState | undefined }) =>
  findPerformancesQuery({ page, pageSize, ...(state ? { state } : {}) });

export const performancesOnSale = findPerformancesQuery({
  state: 'OnSale',
  page: 1,
  pageSize: maxPageSize,
});

export const findDiscountCodes = ({ page, pageSize }: ListQuery) =>
  findDiscountCodesQuery({ page, pageSize });

export const findPayments = ({ page, pageSize }: ListQuery) =>
  findPaymentsQuery({ page, pageSize });
