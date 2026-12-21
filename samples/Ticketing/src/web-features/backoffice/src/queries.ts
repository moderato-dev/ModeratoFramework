import { maxPageSize } from '@moderato-dev/api';
import type { ListQuery } from '@moderato-dev/shell';
import { findPerformancesQuery, listHallsQuery } from '@ticketing/api/catalog';
import { findPaymentsQuery } from '@ticketing/api/payments';
import { findDiscountCodesQuery } from '@ticketing/api/reservations';

export const listHalls = ({ page, pageSize }: ListQuery) =>
  listHallsQuery({ Page: page, PageSize: pageSize });

export const allHalls = listHallsQuery({ Page: 1, PageSize: maxPageSize });

export const findPerformances = ({ page, pageSize }: ListQuery) =>
  findPerformancesQuery({ page, pageSize });

export const findDiscountCodes = ({ page, pageSize }: ListQuery) =>
  findDiscountCodesQuery({ page, pageSize });

export const findPayments = ({ page, pageSize }: ListQuery) =>
  findPaymentsQuery({ page, pageSize });
