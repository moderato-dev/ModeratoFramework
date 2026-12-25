import { createI18n } from '@moderato-dev/i18n';
import { adminArea } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { identityMessages } from './i18n.js';
import { rolesAdminPart } from './index.js';

async function renderAdmin(status: number) {
  const i18n = await createI18n({ language: 'en', namespaces: [identityMessages] });
  const app = testApp({
    features: [adminArea([rolesAdminPart])],
    fetch: (request) =>
      Promise.resolve(
        new URL(request.url).pathname.endsWith('/roles') && status === 200
          ? Response.json({ items: [] })
          : new Response(null, { status }),
      ),
    path: '/admin',
    i18n,
    user: { permissions: [] },
  });
  render(app.element);
}

describe('The roles part of the admin area', () => {
  it('is there for an admin who has the right on this unit only', async () => {
    await renderAdmin(200);

    expect(await screen.findByTestId('admin-roles')).toBeInTheDocument();
  });

  it('is not there when the server refuses the roles of this unit', async () => {
    await renderAdmin(403);

    expect(await screen.findByTestId('admin-empty')).toBeInTheDocument();
  });
});
