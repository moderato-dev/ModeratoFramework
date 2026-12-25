import { createI18n } from '@moderato-dev/i18n';
import { rootRoute, type Feature } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { Link } from '@moderato-dev/ui-contracts/components';
import { createRoute } from '@tanstack/react-router';
import type { AuditAccess, AuditRecordItem } from '../src/api/generated/audit/index.js';
import { auditFeature, auditLogLink, auditMessages, auditTexts } from '../src/index.js';

const orderScope = '0193f000-0000-7000-8000-000000000001';
const mailScope = '0193f000-0000-7000-8000-000000000002';
export const northShop = '0193f000-0000-7000-8000-0000000000f1';
export const unknownScope = '0193f000-0000-7000-8000-000000000009';

export const placed: AuditRecordItem = {
  recordId: '0193f000-0000-7000-8000-00000000000a',
  scopeId: orderScope,
  scopeKey: 'audit.orders.placed',
  scopeParameters: { seats: { kind: 'wholeNumber', value: '2' } },
  category: 'change',
  userId: 'user-42',
  userName: 'Jos Peeters',
  unitId: northShop,
  unitName: 'North / Shop 1',
  application: 'Shop.Host',
  channel: 'web',
  traceId: '4bf92f3577b34da6a3ce929d0e0e4736',
  occurredAt: '2026-12-10T09:00:00+00:00',
  module: 'orders',
  entityType: 'order',
  entityId: '12',
  action: 'changed',
  changes: [
    {
      field: 'state',
      oldValue: null,
      newValue: { kind: 'text', value: 'Placed' },
      isValueExcluded: false,
    },
    { field: 'buyer', oldValue: null, newValue: null, isValueExcluded: true },
    {
      field: 'lines.quantity',
      oldValue: { kind: 'wholeNumber', value: '1' },
      newValue: { kind: 'wholeNumber', value: '2000' },
      isValueExcluded: false,
      row: { id: '3', action: 'changed' },
    },
  ],
  extensions: {},
};

export const mailed: AuditRecordItem = {
  ...placed,
  recordId: '0193f000-0000-7000-8000-00000000000b',
  scopeId: mailScope,
  parentScopeId: orderScope,
  scopeKey: 'audit.mails.sent',
  scopeParameters: {},
  userId: null,
  userName: null,
  systemActor: 'system:job:mails.send',
  triggeredByUserId: 'user-42',
  triggeredByUserName: 'Jos Peeters',
  unitId: null,
  unitName: null,
  channel: null,
  entityType: 'mail',
  entityId: '7',
  action: 'created',
  changes: [],
};

export const signedIn: AuditRecordItem = {
  ...mailed,
  recordId: '0193f000-0000-7000-8000-00000000000c',
  systemActor: null,
  triggeredByUserId: null,
  triggeredByUserName: null,
  scopeId: '0193f000-0000-7000-8000-000000000003',
  parentScopeId: null,
  scopeKey: 'audit.security.signed-in',
  scopeParameters: { scheme: { kind: 'text', value: 'Entra' } },
  category: 'security',
  module: 'identity',
};

const choices = {
  units: [
    { id: northShop, name: 'North / Shop 1' },
    { id: '0193f000-0000-7000-8000-0000000000f2', name: 'South / Shop 2' },
  ],
  users: [{ id: 'user-42', name: 'Jos Peeters' }],
};

const everything: AuditAccess = {
  modules: ['identity', 'orders'],
  hasUnits: true,
  hasUserNames: true,
};

export function backend(
  access: AuditAccess = everything,
  records: AuditRecordItem[] = [placed, mailed, signedIn],
) {
  const searches: Record<string, unknown>[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname, searchParams } = new URL(request.url);
    if (pathname === '/api/moderato/audit/access') {
      return Response.json(access);
    }
    const kind = /audit\/(units|users)$/.exec(pathname)?.[1] as keyof typeof choices | undefined;
    if (kind) {
      const search = searchParams.get('search') ?? '';
      return Response.json({
        items: choices[kind].filter(({ id, name }) => id === search || name.includes(search)),
        hasMore: false,
      });
    }
    if (pathname === '/api/moderato/audit/records') {
      const body = (await request.json()) as Record<string, unknown>;
      searches.push(body);
      const items = records.filter(
        (item) => body['entityId'] === undefined || item.entityId === body['entityId'],
      );
      return Response.json({
        items,
        page: 1,
        pageSize: 25,
        totalItems: items.length,
        totalPages: 1,
      });
    }
    const isKnown = pathname.includes(orderScope) || pathname.includes(mailScope);
    return Response.json({
      rootScopeId: orderScope,
      records: isKnown ? [placed, mailed] : [],
      isTruncated: false,
    });
  };
  return { fetch, searches };
}

const orderPage: Feature = {
  id: 'orders',
  routes: [
    createRoute({
      getParentRoute: () => rootRoute,
      path: 'orders',
      component: () => (
        <Link
          to={auditLogLink({ module: 'orders', entityType: 'order', entityId: '12' })}
          testId="order-history"
        >
          History
        </Link>
      ),
    }),
  ],
};

const appTexts = auditTexts({
  '../../Orders/Orders.Domain.Shared/locales/en.json': () =>
    Promise.resolve({
      'audit.orders.placed': 'Placed an order for {seats, plural, one {# seat} other {# seats}}',
      'audit.orders.refunded': 'Refunded an order: {reason}',
      'audit.orders.refunded.short': 'Refunded an order',
      'audit.entity.order': 'Order',
      'orders.closed': 'The order is closed.',
    }),
  '../../Shipping/Shipping.Domain.Shared/locales/en.json': () =>
    Promise.resolve({ 'audit.field.order.state': 'State' }),
});

const auditor = ['orders.audit.read-changes', 'identity.audit.read-security'];

export async function renderAt(
  path: string,
  {
    access,
    records,
    permissions = auditor,
  }: { access?: AuditAccess; records?: AuditRecordItem[]; permissions?: string[] } = {},
) {
  const { fetch, searches } = backend(access, records);
  const i18n = await createI18n({ language: 'en', namespaces: [auditMessages, appTexts] });
  const app = testApp({
    features: [orderPage, auditFeature],
    fetch,
    path,
    i18n,
    user: { permissions },
  });
  return { ...app, searches };
}
