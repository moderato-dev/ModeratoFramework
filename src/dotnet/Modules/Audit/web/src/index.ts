import { defineFeature } from '@moderato-dev/shell';
import { canReadAudit } from './lib/auditRights.js';
import { auditLogRoute } from './routes.js';

export { auditMessages, auditTexts } from './i18n.js';
export type { AuditCategory, AuditChannel, AuditFilters } from './lib/auditFilters.js';
export { auditLogLink } from './lib/auditLogLink.js';

/** The audit log for administrators: `/audit`, for users who may see the records of at least one module. */
export const auditFeature = defineFeature({
  id: 'audit',
  routes: [auditLogRoute],
  navigation: [
    {
      label: 'Audit log',
      labelKey: 'title',
      namespace: 'audit',
      to: '/audit',
      permission: canReadAudit,
      isAllowed: async () => {
        const { getAuditAccess } = await import('./api/generated/audit/index.js');
        return (await getAuditAccess()).modules.length > 0;
      },
    },
  ],
});
