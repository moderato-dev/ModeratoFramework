import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import type { MailTextResponse } from '../src/api/generated/mail-templates/index.js';
import {
  mailTemplatesFeature,
  mailTemplatesMessages,
  platformMailTemplatesFeature,
} from '../src/index.js';

export const text: MailTextResponse = {
  mailType: 'shop.order-placed',
  name: 'Order placed',
  description: 'Sent when a customer placed an order.',
  language: 'en',
  languages: ['en', 'nl'],
  canEdit: true,
  subject: 'Order {{ number }}',
  body: 'Thank you',
  origin: 'Original',
  isOutdated: false,
  originalSubject: 'Order {{ number }}',
  originalBody: 'Thank you',
  version: 0,
  fields: [
    { name: 'number', type: 'string', fields: [] },
    { name: 'app', type: 'app', fields: [{ name: 'name', type: 'string', fields: [] }] },
  ],
};

const mails = {
  languages: ['en', 'nl'],
  mails: [
    {
      mailType: text.mailType,
      name: text.name,
      description: text.description,
      canEdit: true,
      changedLanguages: ['nl'],
    },
    {
      mailType: 'shop.security-notice',
      name: 'Security notice',
      description: 'Sent after a change of the security settings.',
      canEdit: false,
      changedLanguages: [],
    },
  ],
};

const versions = [
  { version: 3, subject: null, body: null, changedAt: '2026-12-03T10:00:00Z', changedBy: 'Ada' },
  {
    version: 2,
    subject: 'Older subject',
    body: 'Older text',
    changedAt: '2026-12-02T10:00:00Z',
    changedBy: 'Ada',
  },
];

const refusal = {
  type: 'about:blank',
  title: 'One or more validation errors occurred.',
  status: 400,
  errors: { Body: ['total is not a field of this mail.'] },
};

export interface Call {
  method: string;
  path: string;
  ifMatch: string | null;
  body: unknown;
}

/** The API with two mails; the answers for one text come from `shown`, and `isRefused` refuses every change. */
export function backend({
  shown = {},
  isRefused = false,
}: { shown?: Partial<MailTextResponse>; isRefused?: boolean } = {}) {
  const calls: Call[] = [];
  let current = { ...text, ...shown };
  const fetch = async (request: Request): Promise<Response> => {
    const path = new URL(request.url).pathname.replace('/api/moderato/mail-templates', '');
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
      return Response.json(path.endsWith('/texts') ? mails : current);
    }
    const sent = await request.text();
    const body = sent ? (JSON.parse(sent) as { subject: string; body: string }) : null;
    calls.push({ method: request.method, path, ifMatch: request.headers.get('If-Match'), body });
    if (isRefused) {
      return Response.json(refusal, {
        status: 400,
        headers: { 'Content-Type': 'application/problem+json' },
      });
    }
    if (path.endsWith('/preview')) {
      return Response.json({ subject: 'Order 42', html: '<p>Hello</p>', text: 'Hello' });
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
  permissions = ['mail-templates.texts.manage-tenant', 'mail-templates.texts.manage-platform'],
) {
  const i18n = await createI18n({ language: 'en', namespaces: [mailTemplatesMessages] });
  return testApp({
    features: [mailTemplatesFeature, platformMailTemplatesFeature],
    fetch,
    path,
    i18n,
    user: { permissions },
  });
}
