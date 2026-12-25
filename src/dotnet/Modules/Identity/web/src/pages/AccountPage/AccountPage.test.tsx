import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

const account = {
  name: 'Ada Lovelace',
  isNameReadOnly: false,
  email: 'ada@example.test',
  isEmailVerified: true,
  language: 'en',
  languages: ['en', 'nl'],
  timeZone: 'Europe/Brussels',
  fields: [
    { key: 'jobTitle', label: 'Job title', maxLength: 20, isRequired: true, value: 'Analyst' },
  ],
  hasAvatars: false,
  logins: [{ scheme: 'oidc', name: 'Contoso' }],
  password: { minLength: 8 },
  version: 3,
};

const sessions = {
  items: [
    {
      userSessionId: 's1',
      scheme: 'local',
      signedInAt: '2026-12-01T10:00:00Z',
      lastSeenAt: '2026-12-01T10:00:00Z',
      isOpen: true,
      userAgent: 'Firefox',
    },
  ],
  page: 1,
  pageSize: 10,
  totalItems: 1,
  totalPages: 1,
};

function backend(refuseSave = false) {
  const calls: { method: string; path: string; ifMatch: string | null; body: unknown }[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname } = new URL(request.url);
    const text = request.method === 'GET' ? '' : await request.text();
    calls.push({
      method: request.method,
      path: pathname,
      ifMatch: request.headers.get('If-Match'),
      body: text ? (JSON.parse(text) as unknown) : null,
    });
    if (pathname.endsWith('/account/sessions')) {
      return request.method === 'GET'
        ? Response.json(sessions)
        : new Response(null, { status: 204 });
    }
    if (refuseSave && request.method === 'PUT') {
      return Response.json(
        { type: 'about:blank', title: 'Precondition Failed', status: 412 },
        { status: 412, headers: { 'Content-Type': 'application/problem+json' } },
      );
    }
    if (pathname.endsWith('/account/profile') || request.method === 'PUT') {
      return Response.json(account);
    }
    return Response.json(account);
  };
  return { fetch, calls };
}

describe('The own account', () => {
  it('shows the profile, the linked accounts and the sign-ins', async () => {
    render((await renderAt('/my-account', { fetch: backend().fetch })).element);

    expect(await screen.findByTestId('profile-name')).toHaveValue('Ada Lovelace');
    expect(screen.getByTestId('profile-jobTitle')).toHaveValue('Analyst');
    expect(screen.getByTestId('profile-email')).toHaveValue('ada@example.test');
    expect(screen.getByTestId('logins')).toHaveTextContent('Contoso');
    expect(await screen.findByTestId('sessions')).toHaveTextContent('Firefox');
  });

  it('shows the cards of other modules after its own', async () => {
    render((await renderAt('/my-account', { fetch: backend().fetch })).element);

    const card = await screen.findByTestId('other-card');

    expect(
      screen.getByTestId('sessions').compareDocumentPosition(card) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it('saves a changed profile with the version it read', async () => {
    const { fetch, calls } = backend();
    render((await renderAt('/my-account', { fetch })).element);

    const field = await screen.findByTestId('profile-jobTitle');
    await userEvent.clear(field);
    await userEvent.type(field, 'Engineer');
    await userEvent.click(screen.getByTestId('profile-save'));

    await waitFor(() => {
      expect(calls.find((call) => call.method !== 'GET')).toMatchObject({
        ifMatch: '"3"',
        body: { name: 'Ada Lovelace', fields: { jobTitle: 'Engineer' } },
      });
    });
  });

  it('says it saved after a saved profile', async () => {
    render((await renderAt('/my-account', { fetch: backend().fetch })).element);

    const field = await screen.findByTestId('profile-jobTitle');
    await userEvent.clear(field);
    await userEvent.type(field, 'Engineer');
    await userEvent.click(screen.getByTestId('profile-save'));

    expect(await screen.findByTestId('profile-saved')).toBeInTheDocument();
  });

  it('never says it saved after a refused save, also with the old values back', async () => {
    const { fetch, calls } = backend(true);
    render((await renderAt('/my-account', { fetch })).element);

    const field = await screen.findByTestId('profile-jobTitle');
    await userEvent.clear(field);
    await userEvent.type(field, 'Engineer');
    await userEvent.click(screen.getByTestId('profile-save'));
    await waitFor(() => {
      expect(calls.some((call) => call.method === 'PUT')).toBe(true);
    });
    await userEvent.clear(field);
    await userEvent.type(field, 'Analyst');

    expect(screen.queryByTestId('profile-saved')).not.toBeInTheDocument();
  });

  it('signs out everywhere', async () => {
    const { fetch, calls } = backend();
    render((await renderAt('/my-account', { fetch })).element);

    await userEvent.click(await screen.findByTestId('sessions-end-all'));

    await waitFor(() => {
      expect(
        calls.some((call) => call.method === 'DELETE' && call.path.endsWith('/account/sessions')),
      ).toBe(true);
    });
  });
});
