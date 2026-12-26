import { createI18n } from '@moderato-dev/i18n';
import { platformSettings, tenantSettings } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { render } from '@testing-library/react';
import {
  backofficeMessages,
  orderSettingsSection,
  platformOrderSettingsSection,
} from '../src/index.js';

export interface Answer {
  status?: number;
  body?: unknown;
}

/** The settings places on a backend with one settings resource: `put` changes what the next `GET` gives. */
export async function renderSettings(
  path: string,
  settings: object,
  put: (body: object) => Answer & { settings?: object } = () => ({}),
) {
  const saved: object[] = [];
  let current = settings;
  async function fetch(request: Request): Promise<Response> {
    if (request.url.includes('/tenants-to-correct')) {
      return Response.json({ tenants: 3 });
    }

    if (request.method === 'GET') {
      return Response.json(current);
    }

    const body = (await request.json()) as object;
    saved.push(body);
    const answer = put(body);
    current = answer.settings ?? current;
    return answer.status
      ? Response.json(
          { status: answer.status, ...(answer.body as object) },
          { status: answer.status },
        )
      : new Response(null, { status: 204 });
  }

  const { element } = testApp({
    features: [
      tenantSettings([orderSettingsSection]),
      platformSettings([platformOrderSettingsSection]),
    ],
    fetch,
    path,
    i18n: await createI18n({ language: 'en', namespaces: [backofficeMessages] }),
    user: {
      permissions: ['reservations.settings.manage-tenant', 'reservations.settings.manage-platform'],
    },
  });
  render(element);
  return { saved };
}
