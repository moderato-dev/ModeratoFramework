import { screen, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ok, refused, renderSignIn, state } from './render.js';

const question = (rest: object = {}) =>
  ok(
    state('link-login', {
      data: {
        email: 'ann@contoso.com',
        isCodeNeeded: true,
        oldSignInUrl: null,
        isOtherAccount: false,
        ...rest,
      },
    }),
  );

describe('a new login with a known address', () => {
  it('asks the code of the mail, also typed with spaces, and goes on', async () => {
    const { requests, goTo, user } = await renderSignIn([
      question(),
      ok(state('done', { url: '/orders' })),
    ]);
    expect(await screen.findByTestId('code-text')).toHaveTextContent('ann@contoso.com');

    await user.type(screen.getByTestId('code'), '1234 5678{Enter}');

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/orders');
    });
    expect(requests.at(-1)).toMatchObject({
      url: '/bff/sign-in/steps/link-login',
      body: { code: '12345678' },
    });
  });

  it('sends nothing without a code', async () => {
    const { requests, user } = await renderSignIn([question()]);

    await user.click(await screen.findByTestId('code-submit'));

    expect(requests).toHaveLength(1);
  });

  it('says that the code is wrong and sends a new one', async () => {
    const { requests, user } = await renderSignIn([
      question(),
      refused('identity.login-code-wrong'),
      question(),
    ]);
    await user.type(await screen.findByTestId('code'), '1{Enter}');
    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent(/wrong or too old/);

    await user.click(screen.getByTestId('new-code'));

    await waitFor(() => {
      expect(screen.queryByTestId('sign-in-problem')).not.toBeInTheDocument();
    });
    expect(requests.at(-1)?.body).toEqual({ isNewCodeWanted: true });
  });

  it('says how long to wait after too many codes', async () => {
    const { user } = await renderSignIn([
      question(),
      refused('identity.login-code-limited', 429, {}, { 'Retry-After': '3600' }),
    ]);

    await user.type(await screen.findByTestId('code'), '1{Enter}');

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('60 minutes');
  });

  it('goes to the old sign-in, and says when that was another account', async () => {
    const { goTo, user } = await renderSignIn([
      question({ isCodeNeeded: false, oldSignInUrl: '/bff/login/prove', isOtherAccount: true }),
    ]);
    expect(await screen.findByTestId('other-account')).toHaveTextContent('ann@contoso.com');

    await user.click(screen.getByTestId('old-sign-in'));

    expect(goTo).toHaveBeenCalledWith('/bff/login/prove');
  });
});

describe('a login of the other own account', () => {
  const merge = () => ok(state('merge-users', { data: { name: 'Ann P.' } }));

  it('makes one account after a confirmation', async () => {
    const { requests, goTo, user } = await renderSignIn([
      merge(),
      ok(state('done', { url: '/my-account?login=merged' })),
    ]);
    expect(await screen.findByTestId('merge-users-text')).toHaveTextContent('Ann P.');

    await user.click(screen.getByTestId('merge-users'));

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/my-account?login=merged');
    });
    expect(requests.at(-1)?.url).toBe('/bff/sign-in/steps/merge-users');
  });

  it('keeps two accounts', async () => {
    const { requests, user } = await renderSignIn([merge(), ok(state('identifier'))]);

    await user.click(await screen.findByTestId('start-again'));

    expect(requests.at(-1)?.url).toBe('/bff/sign-in/restart');
  });
});
