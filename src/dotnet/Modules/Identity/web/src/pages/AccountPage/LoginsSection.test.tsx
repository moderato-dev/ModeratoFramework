import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

const work = { loginId: 'l1', scheme: 'oidc', issuer: 'https://login.contoso.test', name: 'Work' };
const home = { loginId: 'l2', scheme: 'oidc', issuer: 'https://id.example.test', name: 'Home' };

interface Options {
  logins?: object[];
  canChangeLogins?: boolean;
  isRefused?: boolean;
}

async function open(
  path: string,
  { logins = [work, home], canChangeLogins = true, isRefused = false }: Options = {},
) {
  const removed: string[] = [];
  const fetch = (request: Request) => {
    const { pathname } = new URL(request.url);
    if (pathname.endsWith('/account/sessions')) {
      return Promise.resolve(
        Response.json({ items: [], page: 1, pageSize: 10, totalItems: 0, totalPages: 0 }),
      );
    }
    if (request.method === 'DELETE') {
      removed.push(pathname.replace(/^.*\/identity/, ''));
      return Promise.resolve(
        isRefused
          ? Response.json(
              { status: 422, code: 'identity.last-login', detail: 'The last one stays.' },
              { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
            )
          : new Response(null, { status: 204 }),
      );
    }
    return Promise.resolve(
      Response.json({
        name: 'Ada',
        isNameReadOnly: true,
        languages: ['en'],
        fields: [],
        hasAvatars: false,
        canChangeEmail: false,
        canChangeLogins,
        logins,
        version: 1,
      }),
    );
  };
  render((await renderAt(path, { fetch })).element);
  await screen.findByTestId('logins');
  return removed;
}

describe('The logins of the own account', () => {
  it('are removed after a confirmation', async () => {
    const removed = await open('/my-account');

    await userEvent.click(screen.getByTestId('remove-login-l2'));
    expect(removed).toEqual([]);
    await userEvent.click(await screen.findByTestId('remove-login-confirm'));

    await waitFor(() => {
      expect(screen.queryByTestId('remove-login-dialog')).not.toBeInTheDocument();
    });
    expect(removed).toEqual(['/account/logins/l2']);
  });

  it('say why one could not be removed', async () => {
    await open('/my-account', { isRefused: true });

    await userEvent.click(screen.getByTestId('remove-login-l1'));
    await userEvent.click(await screen.findByTestId('remove-login-confirm'));

    expect(await screen.findByTestId('remove-login-problem')).toHaveTextContent('The last one');
  });

  it('keep the last one', async () => {
    await open('/my-account', { logins: [work] });

    expect(screen.getByTestId('add-login')).toBeInTheDocument();
    expect(screen.queryByTestId('remove-login-l1')).not.toBeInTheDocument();
  });

  it('are only shown in an app without login links', async () => {
    await open('/my-account', { canChangeLogins: false });

    expect(screen.getByTestId('logins')).toHaveTextContent('Work');
    expect(screen.queryByTestId('add-login')).not.toBeInTheDocument();
    expect(screen.queryByTestId('remove-login-l1')).not.toBeInTheDocument();
  });

  it.each([
    ['added', /also sign in/],
    ['in-use', /Somebody else/],
  ])('say how adding one ended: %s', async (result, text) => {
    await open(`/my-account?login=${result}`);

    expect(screen.getByTestId('login-result')).toHaveTextContent(text);
  });

  it('say nothing about another text in the address', async () => {
    await open('/my-account?login=hello');

    expect(screen.queryByTestId('login-result')).not.toBeInTheDocument();
  });
});
