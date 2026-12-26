import { createI18n } from '@moderato-dev/i18n';
import type { User } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { platformFeature, platformMessages } from '../src/index.js';

export const message = {
  kind: 'Message',
  id: 'message-1',
  type: 'payments.payment-succeeded.v1',
  at: '2026-12-25T09:00:00+00:00',
  error: 'Rejected',
  attempts: 3,
  source: 'payments',
  tenantId: '0193f000-0000-7000-8000-00000000000a',
};
export const job = {
  kind: 'Job',
  id: 'job-7',
  type: 'mail.send-mail',
  at: '2026-12-25T08:00:00+00:00',
  error: 'Dead after attempt 3',
  attempts: 3,
  source: 'mail',
  tenantId: null,
};

export const allPermissions = [
  'platform.dead-letters.read',
  'platform.dead-letters.content',
  'platform.dead-letters.replay',
  'platform.dead-letters.discard',
];

/** One message and one job, as the API answers; `sent` lists every call. */
export function backend() {
  const dead = [message, job];
  const sent: { url: string; body: { kind?: string; id?: string; search?: string } }[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname } = new URL(request.url);
    const text = await request.text();
    const body = (text ? JSON.parse(text) : {}) as { kind?: string; id?: string; search?: string };
    sent.push({ url: `${request.method} ${pathname}`, body });
    if (pathname.endsWith('/dead-letters/content')) {
      return Response.json({
        kind: body.kind,
        id: body.id,
        error: "Rejected: field 'iban' is wrong",
        body: '{"iban":"BE68"}',
      });
    }
    if (pathname.endsWith('/replay') || pathname.endsWith('/discard')) {
      const index = dead.findIndex((item) => item.id === body.id);
      if (index < 0) {
        return Response.json({ status: 404, title: 'Not Found' }, { status: 404 });
      }
      dead.splice(index, 1);
      return new Response(null, { status: 204 });
    }
    const items = dead.filter(
      (item) =>
        (!body.kind || item.kind === body.kind) && item.type.includes(body.search ?? '') && true,
    );
    return Response.json({
      items,
      page: 1,
      pageSize: 25,
      totalItems: items.length,
      totalPages: 1,
    });
  };
  return { fetch, sent };
}

export async function renderAt(
  path: string,
  {
    user = {},
    fetch = backend().fetch,
  }: {
    user?: Omit<Partial<User>, 'permissions'> & { permissions?: string[] };
    fetch?: (request: Request) => Promise<Response>;
  } = {},
) {
  const i18n = await createI18n({ language: 'en', namespaces: [platformMessages] });
  return testApp({
    features: [platformFeature],
    fetch,
    path,
    i18n,
    user: { permissions: allPermissions, ...user },
  });
}
