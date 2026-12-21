import { defaultPageSize } from '@moderato-dev/api';
import { findOrdersQuery } from '@ticketing/api/reservations';

export const findMyOrders = (customerId: string, page: number) =>
  findOrdersQuery({ customerId, page, pageSize: defaultPageSize });
