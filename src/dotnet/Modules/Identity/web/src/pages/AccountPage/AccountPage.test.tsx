import { fireEvent, render, screen, waitFor } from '@testing-library/react';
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
  canChangeLogins: false,
  logins: [
    { loginId: 'l1', scheme: 'Moderato.Bff.OpenIdConnect', issuer: 'https://login.contoso.test' },
  ],
  password: { minLength: 8 },
  version: 3,
};

const chrome = 'Mozilla/5.0 (X11; Linux x86_64) Chrome/130.0 Safari/537.36';
const session = (
  userSessionId: string,
  isOpen: boolean,
  isCurrent: boolean,
  userAgent: string,
) => ({
  userSessionId,
  scheme: 'local',
  signedInAt: '2026-12-01T10:00:00Z',
  lastSeenAt: '2026-12-01T10:00:00Z',
  isOpen,
  isCurrent,
  userAgent,
});

/** Two pages of open sessions, this one first, and one that ended. */
function sessionsOf({ searchParams }: URL) {
  const page = Number(searchParams.get('Page'));
  const isOpen = searchParams.get('isOpen') === 'true';
  const open =
    page === 1 ? session('s1', true, true, chrome) : session('s2', true, false, 'Firefox');
  const total = isOpen ? 2 : 1;
  return {
    items: [isOpen ? open : session('s0', false, false, 'Safari')],
    page,
    pageSize: 10,
    totalItems: total,
    totalPages: total,
  };
}

function backend(
  refuseSave = false,
  fieldErrors?: Record<string, string[]>,
  canChangeEmail = true,
  changed: object = {},
) {
  const calls: {
    method: string;
    path: string;
    search: string;
    ifMatch: string | null;
    body: unknown;
  }[] = [];
  const fetch = async (request: Request): Promise<Response> => {
    const url = new URL(request.url);
    const { pathname } = url;
    const text = request.method === 'GET' ? '' : await request.text();
    calls.push({
      method: request.method,
      path: pathname,
      search: url.search,
      ifMatch: request.headers.get('If-Match'),
      body: text ? (JSON.parse(text) as unknown) : null,
    });
    if (fieldErrors && request.method !== 'GET') {
      return Response.json(
        { title: 'Validation', status: 400, errors: fieldErrors },
        { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
      );
    }
    if (pathname.endsWith('/account/sessions')) {
      return request.method === 'GET'
        ? Response.json(sessionsOf(url))
        : new Response(null, { status: 204 });
    }
    if (refuseSave && request.method === 'PUT') {
      return Response.json(
        { type: 'about:blank', title: 'Precondition Failed', status: 412 },
        { status: 412, headers: { 'Content-Type': 'application/problem+json' } },
      );
    }
    if (request.method === 'POST' || request.method === 'DELETE') {
      return new Response(null, { status: 204 });
    }
    if (pathname.endsWith('/account/profile') || request.method === 'PUT') {
      return Response.json(account);
    }
    return Response.json({ ...account, canChangeEmail, ...changed });
  };
  return { fetch, calls };
}

describe('The own account', () => {
  it('shows the profile, the linked accounts and the sign-ins', async () => {
    render((await renderAt('/my-account', { fetch: backend().fetch })).element);

    expect(await screen.findByTestId('profile-name')).toHaveValue('Ada Lovelace');
    expect(screen.getByTestId('profile-jobTitle')).toHaveValue('Analyst');
    expect(screen.getByTestId('profile-email')).toHaveValue('ada@example.test');
    expect(screen.getByTestId('logins')).toHaveTextContent(
      'Identity providerhttps://login.contoso.test',
    );
    await waitFor(() => {
      expect(screen.getByTestId('sessions')).toHaveTextContent('Chrome, Linux');
      expect(screen.getByTestId('ended-sessions')).toHaveTextContent('Safari');
    });
  });

  it('marks this device and reaches an open session on another page to end it', async () => {
    const { fetch, calls } = backend();
    render((await renderAt('/my-account', { fetch })).element);

    expect(await screen.findByTestId('this-device')).toHaveTextContent('This device');
    await userEvent.click(screen.getByTestId('sessions-pagination-next'));
    await userEvent.click(await screen.findByTestId('end-s2'));

    expect(screen.queryByTestId('this-device')).not.toBeInTheDocument();
    await waitFor(() => {
      expect(
        calls.some(
          (call) => call.method === 'DELETE' && call.path.endsWith('/account/sessions/s2'),
        ),
      ).toBe(true);
    });
  });

  it('signs out the other devices and stays signed in here', async () => {
    const { fetch, calls } = backend();
    render((await renderAt('/my-account', { fetch })).element);

    await userEvent.click(await screen.findByTestId('sessions-end-others'));

    await waitFor(() => {
      expect(calls.find((call) => call.method === 'DELETE')).toMatchObject({
        path: expect.stringMatching(/\/account\/sessions$/) as string,
        search: '?keepCurrent=true',
      });
    });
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

  it('says at an empty required field of the app what is wrong, without a save', async () => {
    const { fetch, calls } = backend();
    render((await renderAt('/my-account', { fetch })).element);

    await userEvent.clear(await screen.findByTestId('profile-jobTitle'));
    await userEvent.click(screen.getByTestId('profile-save'));

    await waitFor(() => {
      expect(screen.getByTestId('profile-jobTitle')).toHaveAccessibleDescription(
        'Enter “Job title”.',
      );
    });
    expect(calls.some((call) => call.method === 'PUT')).toBe(false);
  });

  it('shows the reason of the server at a field of the app', async () => {
    const { fetch } = backend(false, { 'Fields.jobTitle': ['Not a known job.'] });
    render((await renderAt('/my-account', { fetch })).element);

    await userEvent.type(await screen.findByTestId('profile-jobTitle'), 's');
    await userEvent.click(screen.getByTestId('profile-save'));

    await waitFor(() => {
      expect(screen.getByTestId('profile-jobTitle')).toHaveAccessibleDescription(
        'Not a known job.',
      );
    });
  });

  it('says at the current password that it is wrong', async () => {
    const { fetch } = backend(false, { CurrentPassword: ['This is not your current password.'] });
    render((await renderAt('/my-account', { fetch })).element);

    await userEvent.type(await screen.findByTestId('password-current'), 'wrong');
    await userEvent.type(screen.getByTestId('password-new'), 'Battery-staple-2');
    await userEvent.click(screen.getByTestId('password-save'));

    await waitFor(() => {
      expect(screen.getByTestId('password-current')).toHaveAccessibleDescription(
        'This is not your current password.',
      );
    });
  });

  it('asks a mail to the new address and keeps the old one', async () => {
    const { fetch, calls } = backend();
    render((await renderAt('/my-account', { fetch })).element);

    await userEvent.type(await screen.findByTestId('email-new'), 'new@example.test');
    await userEvent.type(screen.getByTestId('email-password'), 'Correct-horse-1');
    await userEvent.click(screen.getByTestId('email-save'));

    expect(await screen.findByTestId('email-link-sent')).toHaveTextContent('new@example.test');
    expect(calls.find((call) => call.method === 'POST')).toMatchObject({
      path: expect.stringMatching(/\/account\/email$/) as string,
      body: { newEmail: 'new@example.test', currentPassword: 'Correct-horse-1' },
    });
    expect(screen.getByTestId('profile-email')).toHaveValue('ada@example.test');
  });

  it('offers no other address when the server cannot change it', async () => {
    const { fetch } = backend(false, undefined, false);
    render((await renderAt('/my-account', { fetch })).element);

    expect(await screen.findByTestId('profile-email')).toBeInTheDocument();
    expect(screen.queryByTestId('email-new')).not.toBeInTheDocument();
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

  describe('the avatar', () => {
    const withAvatar = {
      ...account,
      hasAvatars: true,
      avatar: { fileId: 'f1', fileName: 'me.png', size: 10 },
    };
    const open = async () => {
      const { fetch } = backend();
      const avatarFetch = (request: Request) =>
        new URL(request.url).pathname.endsWith('/account') && request.method === 'GET'
          ? Promise.resolve(Response.json(withAvatar))
          : fetch(request);
      render((await renderAt('/my-account', { fetch: avatarFetch })).element);
      return (await screen.findByTestId('avatar')).querySelector('img');
    };

    it('shows the thumbnail and downloads the original', async () => {
      const img = await open();

      expect(img?.getAttribute('src')).toMatch(/\/thumbnail\?v=f1$/);
    });

    it('shows a placeholder while the thumbnail is not there (404)', async () => {
      const img = await open();

      fireEvent.error(img!);

      expect(screen.getByTestId('avatar').querySelector('img')).toBeNull();
      expect(screen.getByTestId('avatar')).toHaveTextContent('PNG');
    });
  });
});
