import { createI18n } from '@moderato-dev/i18n';
import { adminArea } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';
import { backofficeMessages } from './i18n.js';
import { venueAdminPart } from './index.js';

async function renderAdmin(address: string, canManage: boolean) {
  window.history.pushState({}, '', address);
  const i18n = await createI18n({ language: 'en', namespaces: [backofficeMessages] });
  const asked: string[] = [];
  const app = testApp({
    features: [adminArea([venueAdminPart])],
    fetch: (request) => {
      asked.push(new URL(request.url).pathname);
      return Promise.resolve(Response.json({ canManage }));
    },
    path: '/admin',
    i18n,
    user: { permissions: [] },
  });
  render(app.element);
  return asked;
}

describe('The venue part of the admin area', () => {
  afterEach(() => {
    window.history.pushState({}, '', '/');
  });

  it('is there for a venue admin, who has the right on this venue only', async () => {
    await renderAdmin('/v/city-theatre/admin', true);

    expect(await screen.findByTestId('admin-venue')).toBeInTheDocument();
  });

  it('is not there when the server says the right is for another venue', async () => {
    await renderAdmin('/v/riverside-hall/admin', false);

    expect(await screen.findByTestId('admin-empty')).toBeInTheDocument();
  });

  it('does not ask outside a venue', async () => {
    const asked = await renderAdmin('/admin', true);

    expect(await screen.findByTestId('admin-empty')).toBeInTheDocument();
    expect(asked).toEqual([]);
  });
});
