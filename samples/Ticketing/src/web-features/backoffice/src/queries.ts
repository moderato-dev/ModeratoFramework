import { defaultPageSize, maxPageSize } from '@moderato-dev/api';
import { findPerformancesQuery, listHallsQuery } from '@ticketing/api/catalog';
import { findPaymentsQuery } from '@ticketing/api/payments';
import { findDiscountCodesQuery } from '@ticketing/api/reservations';

export const listHalls = (page: number) => listHallsQuery({ Page: page, PageSize: defaultPageSize });

/** Halls for the hall picker of the schedule form (one largest page). */
export const allHalls = listHallsQuery({ Page: 1, PageSize: maxPageSize });

export const findPerformances = (page: number) => findPerformancesQuery({ page, pageSize: defaultPageSize });

export const findDiscountCodes = (page: number) => findDiscountCodesQuery({ page, pageSize: defaultPageSize });

export const findPayments = (page: number) => findPaymentsQuery({ page, pageSize: defaultPageSize });
