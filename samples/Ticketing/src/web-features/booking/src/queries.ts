import { defaultPageSize } from '@moderato-dev/api';
import { findOrdersQuery } from '@ticketing/api/reservations';

/** The orders of one customer, a page at a time. */
export const findMyOrders = (customerId: string, page: number) =>
  findOrdersQuery({ customerId, page, pageSize: defaultPageSize });
