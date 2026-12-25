import { createI18n } from '@moderato-dev/i18n';
import { tenantSettings } from '@moderato-dev/shell';
import { testApp } from '@moderato-dev/shell/testing';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { organisationSettingsSection, tenantsMessages } from '../../index.js';

const profile = { name: 'Acme', contactName: 'Jo', contactEmail: 'jo@acme.example', version: 3 };

async function renderSection(permissions: string[], refusal?: object) {
  let current = profile;
  const saved: { body: unknown; ifMatch: string | null }[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    if (request.method === 'GET') {
      return Response.json(current);
    }

    const body = (await request.json()) as typeof profile;
    saved.push({ body, ifMatch: request.headers.get('If-Match') });
    if (refusal) {
      return Response.json(refusal, { status: 422 });
    }
    current = { ...current, ...body, version: current.version + 1 };
    return Response.json(current);
  };
  const { element } = testApp({
    features: [tenantSettings([organisationSettingsSection])],
    fetch,
    path: '/settings/organisation',
    i18n: await createI18n({ language: 'en', namespaces: [tenantsMessages] }),
    user: { permissions },
  });
  render(element);
  return { saved };
}

const name = () => screen.findByTestId('organisation-name');

describe('The organisation settings', () => {
  it('show the name and the contact of the own organisation', async () => {
    await renderSection(['tenants.profile.read', 'tenants.profile.edit']);

    expect(await name()).toHaveValue('Acme');
    expect(screen.getByTestId('organisation-contact-name')).toHaveValue('Jo');
    expect(screen.getByTestId('organisation-contact-email')).toHaveValue('jo@acme.example');
  });

  it('are saved on the version that was read, and the form is then the saved profile', async () => {
    const { saved } = await renderSection(['tenants.profile.read', 'tenants.profile.edit']);
    await userEvent.clear(await name());
    await userEvent.type(await name(), 'Acme Europe');

    await userEvent.click(screen.getByTestId('organisation-save'));

    await waitFor(() => {
      expect(screen.getByTestId('organisation-save')).toBeDisabled();
    });
    expect(saved).toEqual([
      {
        body: { name: 'Acme Europe', contactName: 'Jo', contactEmail: 'jo@acme.example' },
        ifMatch: '"3"',
      },
    ]);
    expect(await name()).toHaveValue('Acme Europe');
  });

  it('refuse an address that is no email address, in the field, without calling the API', async () => {
    const { saved } = await renderSection(['tenants.profile.read', 'tenants.profile.edit']);
    await userEvent.clear(await screen.findByTestId('organisation-contact-email'));
    await userEvent.type(screen.getByTestId('organisation-contact-email'), 'jo{Enter}');

    await waitFor(() => {
      expect(screen.getByTestId('organisation-contact-email')).toHaveAccessibleDescription(
        'Enter a valid email address.',
      );
    });
    expect(saved).toEqual([]);
  });

  it('are read-only for someone who may only read them', async () => {
    await renderSection(['tenants.profile.read']);

    expect(await name()).toHaveAttribute('readonly');
    expect(screen.queryByTestId('organisation-save')).not.toBeInTheDocument();
  });

  it('refuse a direct link of someone without the right', async () => {
    await renderSection([]);

    expect(await screen.findByTestId('settings-refused')).toBeInTheDocument();
  });
});
