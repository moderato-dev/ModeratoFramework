import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import type { TemplateTextResponse } from '../src/api/generated/notification-templates/index.js';
import {
  notificationTemplatesFeature,
  notificationTemplatesMessages,
  platformNotificationTemplatesFeature,
} from '../src/index.js';

export const text: TemplateTextResponse = {
  typeKey: 'shop.ticket-assigned',
  name: 'Ticket assigned',
  description: 'A ticket is assigned to you.',
  channel: 'mail',
  channels: ['inbox', 'mail'],
  language: 'en',
  languages: ['en', 'nl'],
  canEdit: true,
  title: 'Ticket {{ ticket }} assigned',
  body: 'Thank you',
  origin: 'Original',
  isOutdated: false,
  originalTitle: 'Ticket {{ ticket }} assigned',
  originalBody: 'Thank you',
  version: 0,
  fields: [
    { name: 'assignee', type: 'text' },
    { name: 'ticket', type: 'text' },
  ],
};

const types = {
  languages: ['en', 'nl'],
  types: [
    {
      typeKey: text.typeKey,
      name: text.name,
      description: text.description,
      canEdit: true,
      channels: [
        { channel: 'inbox', changedLanguages: [] },
        { channel: 'mail', changedLanguages: ['nl'] },
      ],
    },
    {
      typeKey: 'shop.security-notice',
      name: 'Security notice',
      description: 'A new device signed in.',
      canEdit: false,
      channels: [{ channel: 'inbox', changedLanguages: [] }],
    },
  ],
};

const versions = [
  { version: 3, title: null, body: null, changedAt: '2026-12-03T10:00:00Z', changedBy: 'Ada' },
  {
    version: 2,
    title: 'Older title',
    body: 'Older text',
    changedAt: '2026-12-02T10:00:00Z',
    changedBy: 'Ada',
  },
];

const refusal = {
  type: 'about:blank',
  title: 'One or more validation errors occurred.',
  status: 400,
  errors: { Body: ['total is not a field of this notification.'] },
};

export interface Call {
  method: string;
  path: string;
  ifMatch: string | null;
  body: unknown;
}

/** The API with two notification types; the answers for one text come from `shown`, and `isRefused` refuses every change. */
export function backend({
  shown = {},
  isRefused = false,
}: { shown?: Partial<TemplateTextResponse>; isRefused?: boolean } = {}) {
  const calls: Call[] = [];
  let current = { ...text, ...shown };
  const fetch = async (request: Request): Promise<Response> => {
    const path = new URL(request.url).pathname.replace('/api/moderato/notification-templates', '');
    if (request.method === 'GET') {
      if (path.endsWith('/versions')) {
        return Response.json({
          items: versions,
          page: 1,
          pageSize: 10,
          totalItems: versions.length,
          totalPages: 1,
        });
      }
      return Response.json(path.endsWith('/texts') ? types : current);
    }
    const sent = await request.text();
    const body = sent ? (JSON.parse(sent) as { title: string; body: string }) : null;
    calls.push({ method: request.method, path, ifMatch: request.headers.get('If-Match'), body });
    if (isRefused) {
      return Response.json(refusal, {
        status: 400,
        headers: { 'Content-Type': 'application/problem+json' },
      });
    }
    if (path.endsWith('/preview')) {
      return Response.json({ title: 'Ticket [ticket] assigned', body: 'Hello' });
    }
    if (request.method === 'PUT' && body) {
      current = { ...current, ...body, origin: 'Tenant', version: current.version + 1 };
    }
    return new Response(null, { status: 204 });
  };
  return { fetch, calls };
}

export async function renderAt(
  path: string,
  fetch: (request: Request) => Promise<Response> = backend().fetch,
  permissions = [
    'notification-templates.texts.manage-tenant',
    'notification-templates.texts.manage-platform',
  ],
) {
  const i18n = await createI18n({ language: 'en', namespaces: [notificationTemplatesMessages] });
  return testApp({
    features: [notificationTemplatesFeature, platformNotificationTemplatesFeature],
    fetch,
    path,
    i18n,
    user: { permissions },
  });
}
