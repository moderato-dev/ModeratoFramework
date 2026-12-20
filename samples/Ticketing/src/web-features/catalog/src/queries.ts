import { maxPageSize } from '@moderato-dev/api';
import { findPerformancesQuery } from '@ticketing/api/catalog';

/** The lookup has no state filter: the page keeps what is on sale (one largest page). */
export const findPerformances = findPerformancesQuery({ page: 1, pageSize: maxPageSize });
