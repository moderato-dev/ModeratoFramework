import type { AuditFilters } from './auditFilters.js';

/** The audit log with filters on, for a `Link` elsewhere in the app: `auditLogLink({ module: 'orders', entityType: 'order', entityId: '12' })`. */
export function auditLogLink(filters: AuditFilters): string {
  const search = new URLSearchParams();
  for (const [name, value] of Object.entries(filters) as [string, string | undefined][]) {
    if (value !== undefined && value !== '') {
      search.set(name, value);
    }
  }
  return `/audit?${search.toString()}`;
}
