import { lazyPage, listDefaults, listSearch, loadFile, rootRoute } from '@moderato-dev/shell';
import { createRoute, stripSearchParams } from '@tanstack/react-router';
import { z } from 'zod/mini';
import { auditCategories, auditChannels } from './lib/auditFilters.js';

// The router reads `?entityId=17` as a number.
const text = z.pipe(z.union([z.string(), z.number()]), z.transform(String));

const auditSearch = listSearch({
  filters: {
    module: z.string(),
    category: z.enum(auditCategories),
    entityType: z.string(),
    entityId: text,
    userId: text,
    systemActor: z.string(),
    triggeredByUserId: text,
    application: text,
    channel: z.enum(auditChannels),
    unitId: z.guid(),
    occurredFrom: z.iso.datetime({ offset: true }),
    occurredBefore: z.iso.datetime({ offset: true }),
  },
});

export const auditLogRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: 'audit',
  validateSearch: auditSearch,
  search: { middlewares: [stripSearchParams(listDefaults(auditSearch))] },
  loaderDeps: ({ search }) => search,
  loader: async ({ context, deps }) => {
    const { findAuditRecords } = await loadFile(() => import('./queries.js'));
    return context.queryClient.query({ ...findAuditRecords(deps), staleTime: 'static' });
  },
  component: lazyPage(() => import('./pages/AuditLogPage/AuditLogPage.js'), 'AuditLogPage'),
});
