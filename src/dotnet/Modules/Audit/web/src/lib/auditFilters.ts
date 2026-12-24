export const auditCategories = ['change', 'read', 'security', 'custom'] as const;
export type AuditCategory = (typeof auditCategories)[number];

export const auditChannels = ['web', 'api', 'mobile', 'mcp'] as const;
export type AuditChannel = (typeof auditChannels)[number];

/** The filters of the screen, as they are in its URL. */
export interface AuditFilters {
  module?: string | undefined;
  category?: AuditCategory | undefined;
  entityType?: string | undefined;
  entityId?: string | undefined;
  userId?: string | undefined;
  /** A job, message handler or integration: `system:job:orders.expire`. */
  systemActor?: string | undefined;
  triggeredByUserId?: string | undefined;
  application?: string | undefined;
  channel?: AuditChannel | undefined;
  unitId?: string | undefined;
  occurredFrom?: string | undefined;
  occurredBefore?: string | undefined;
}
