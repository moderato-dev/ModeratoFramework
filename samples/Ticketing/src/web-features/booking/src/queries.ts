import type { ListQuery } from '@moderato-dev/shell';
import { findOrdersQuery } from '@ticketing/api/reservations';

export const findMyOrders = (customerId: string, { page, pageSize }: ListQuery) =>
  findOrdersQuery({ customerId, page, pageSize });
