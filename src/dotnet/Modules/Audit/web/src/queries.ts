import {
  getAuditScopeTreeQuery,
  searchAuditRecordsQuery,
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
