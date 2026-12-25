import {
  getAuditAccessQuery,
  getAuditScopeTreeQuery,
  searchAuditRecordsQuery,
  searchAuditUnitsQuery,
  searchAuditUsersQuery,
  type AuditRecordsQuery,
} from './api/generated/audit/index.js';
import type { AuditFilters } from './lib/auditFilters.js';

export const findAuditRecords = (search: AuditFilters & { page: number; pageSize: number }) => {
  const filters = {
    module: search.module,
    category: search.category,
    entityType: search.entityType,
    entityId: search.entityId,
    userId: search.userId,
    systemActor: search.systemActor,
    triggeredByUserId: search.triggeredByUserId,
    application: search.application,
    channel: search.channel,
    unitId: search.unitId,
    occurredFrom: search.occurredFrom,
    occurredBefore: search.occurredBefore,
  };
  const active = Object.entries(filters).filter(([, value]) => value !== undefined && value !== '');
  return searchAuditRecordsQuery({
    ...(Object.fromEntries(active) as AuditRecordsQuery),
    page: search.page,
    pageSize: search.pageSize,
  });
};

export const getAuditAction = getAuditScopeTreeQuery;

export const getAccess = getAuditAccessQuery;

/** Both also find an ID: the address of the screen has only that. */
export const suggestUnits = (search: string) => searchAuditUnitsQuery({ search });
export const suggestUsers = (search: string) => searchAuditUsersQuery({ search });
