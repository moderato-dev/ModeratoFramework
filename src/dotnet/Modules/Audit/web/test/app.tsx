import { createI18n, defineNamespace } from '@moderato-dev/i18n';
import { rootRoute, type Feature } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { Link } from '@moderato-dev/ui-contracts/components';
import { createRoute } from '@tanstack/react-router';
import type { AuditRecordItem } from '../src/api/generated/audit/index.js';
import { auditFeature, auditLogLink, auditMessages } from '../src/index.js';

const orderScope = '0193f000-0000-7000-8000-000000000001';
const mailScope = '0193f000-0000-7000-8000-000000000002';
export const unknownScope = '0193f000-0000-7000-8000-000000000009';

export const placed: AuditRecordItem = {
  recordId: '0193f000-0000-7000-8000-00000000000a',
  scopeId: orderScope,
  scopeKey: 'audit.orders.placed',
  scopeParameters: { seats: { kind: 'wholeNumber', value: '2' } },
  category: 'change',
  userId: 'user-42',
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
  channel: null,
  entityType: 'mail',
  entityId: '7',
  action: 'created',
  changes: [],
};

export const signedIn: AuditRecordItem = {
  ...mailed,
  recordId: '0193f000-0000-7000-8000-00000000000c',
  scopeId: '0193f000-0000-7000-8000-000000000003',
  parentScopeId: null,
  scopeKey: 'audit.security.signed-in',
  scopeParameters: { scheme: { kind: 'text', value: 'Entra' } },
  category: 'security',
  module: 'identity',
};

export function backend() {
  const searches: Record<string, unknown>[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname } = new URL(request.url);
    if (pathname === '/api/moderato/audit/records') {
      const body = (await request.json()) as Record<string, unknown>;
      searches.push(body);
      const items = [placed, mailed, signedIn].filter(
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

const appTexts = defineNamespace('orders', {
  en: () =>
    Promise.resolve({
      'audit.orders.placed': 'Placed an order for {seats, plural, one {# seat} other {# seats}}',
      'audit.entity.order': 'Order',
      'audit.field.order.state': 'State',
    }),
});

export async function renderAt(path: string, { fetch, searches } = backend()) {
  const i18n = await createI18n({ language: 'en', namespaces: [auditMessages, appTexts] });
  const app = testApp({
    features: [orderPage, auditFeature],
    fetch,
    path,
    i18n,
    user: { permissions: ['orders.audit.read-changes', 'identity.audit.read-security'] },
  });
  return { ...app, searches };
}
