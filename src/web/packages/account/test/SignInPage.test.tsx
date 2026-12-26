import { screen, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { SignInStepProps } from '../src/step.js';
import { ok, passwordRules, refused, renderSignIn, state } from './render.js';

const changePassword = state('change-password', { userName: 'ann', data: passwordRules });

describe('the first page', () => {
  it('asks only who the user is, then for the password, and goes on when the server is done', async () => {
    const { requests, goTo, user } = await renderSignIn(
      [
        ok(state('identifier')),
        ok(state('password', { userName: 'ann' })),
        ok(state('done', { url: '/orders' })),
      ],
      { search: '?returnUrl=%2Forders' },
    );
    expect(screen.queryByTestId('password')).not.toBeInTheDocument();

    await user.type(screen.getByTestId('user-name'), ' ann {Enter}');
    await user.type(await screen.findByTestId('password'), 'secret{Enter}');

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/orders');
    });
    expect(requests.map(({ method, url, body }) => [method, url, body])).toEqual([
      ['GET', '/bff/sign-in?returnUrl=%2Forders', undefined],
      ['POST', '/bff/sign-in/identifier', { userName: 'ann', returnUrl: '/orders' }],
      ['POST', '/bff/sign-in/password', { password: 'secret' }],
    ]);
    expect(requests.every(({ headers }) => headers.get('X-CSRF') === '1')).toBe(true);
  });

  it('offers the providers and going on as the known user', async () => {
    const { goTo, user } = await renderSignIn([
      ok(
        state('identifier', {
          hasLocalAccounts: false,
          continueAs: { name: 'Ann', url: '/bff/login' },
          methods: [
            { name: 'windows', displayName: 'Windows', url: '/bff/login?scheme=windows' },
            { name: 'oidc', displayName: null, url: '/bff/login?scheme=oidc' },
            { name: 'contoso', displayName: 'Contoso', url: '/bff/login?scheme=contoso' },
          ],
        }),
      ),
    ]);

    expect(screen.getByTestId('continue-as')).toHaveTextContent('Continue as Ann');
    expect(screen.getByTestId('sign-in-windows')).toHaveTextContent('your Windows account');
    expect(screen.getByTestId('sign-in-oidc')).toHaveTextContent('your work account');
    expect(screen.queryByTestId('user-name')).not.toBeInTheDocument();
    await user.click(screen.getByTestId('sign-in-contoso'));
    expect(goTo).toHaveBeenCalledWith('/bff/login?scheme=contoso');
  });

  it('calls the address of the tenant', async () => {
    const { requests } = await renderSignIn([ok(state('identifier'))], { base: '/t/acme' });

    expect(requests[0]?.url).toBe('/t/acme/bff/sign-in');
  });

  it('can be tried again without a connection', async () => {
    const { user } = await renderSignIn([new TypeError('offline'), ok(state('identifier'))]);
    expect(screen.getByTestId('sign-in-problem')).toBeInTheDocument();

    await user.click(screen.getByTestId('retry'));

    expect(await screen.findByTestId('user-name')).toBeInTheDocument();
    expect(screen.queryByTestId('sign-in-problem')).not.toBeInTheDocument();
  });
});

describe('too many requests', () => {
  const tooMany = (headers = {}) => refused('rate-limited', 429, {}, headers);
  const gateway = () => new Response('<html>Slow down</html>', { status: 429 });

  it.each([
    ['en', '42', 'Too many requests. Wait 42 seconds and try again.'],
    ['nl', '300', 'Te veel aanvragen. Wacht 5 minuten en probeer het opnieuw.'],
  ])('says in %s when the page can be tried again (%s s)', async (language, seconds, text) => {
    const { user } = await renderSignIn(
      [tooMany({ 'Retry-After': seconds }), ok(state('identifier'))],
      { language },
    );
    expect(screen.getByTestId('sign-in-problem')).toHaveTextContent(text);

    await user.click(screen.getByTestId('retry'));

    expect(await screen.findByTestId('user-name')).toBeInTheDocument();
  });

  it('says so for a gateway that sends no JSON and no time', async () => {
    await renderSignIn([gateway()]);

    expect(screen.getByTestId('sign-in-problem')).toHaveTextContent(
      'Too many requests. Wait a moment and try again.',
    );
  });

  it('keeps the step where the user was', async () => {
    const { user } = await renderSignIn([
      ok(state('password', { userName: 'ann' })),
      tooMany({ 'Retry-After': '42' }),
    ]);

    await user.type(screen.getByTestId('password'), 'secret{Enter}');

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('Wait 42 seconds');
    expect(screen.getByTestId('password')).toBeInTheDocument();
  });

  it('says so when the sign-in was over and the next step cannot be read', async () => {
    const { user } = await renderSignIn([
      ok(state('password', { userName: 'ann' })),
      refused('bff.sign-in-step-mismatch', 409),
      tooMany({ 'Retry-After': '42' }),
    ]);

    await user.type(screen.getByTestId('password'), 'secret{Enter}');

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('Wait 42 seconds');
  });
});

describe('the password', () => {
  it('links to the page for a forgotten one only when the app has it', async () => {
    const forgotPasswordUrl = '/account/forgot-password?returnUrl=%2F';
    const { goTo, user } = await renderSignIn([
      ok(state('password', { userName: 'ann', forgotPasswordUrl })),
      refused('bff.credentials-refused'),
    ]);

    await user.click(screen.getByTestId('forgot-password'));

    expect(goTo).toHaveBeenCalledWith(forgotPasswordUrl);
  });

  it('has no link without that page', async () => {
    await renderSignIn([ok(state('password', { userName: 'ann' }))]);

    expect(screen.queryByTestId('forgot-password')).not.toBeInTheDocument();
  });

  it('stays on the page after a refusal', async () => {
    const { user } = await renderSignIn([
      ok(state('password', { userName: 'ann' })),
      refused('bff.credentials-refused'),
    ]);

    await user.type(screen.getByTestId('password'), 'wrong{Enter}');

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('not right');
    expect(screen.getByTestId('account')).toHaveValue('ann');
  });

  it.each([
    ['en', '42', 'Wait 42 seconds and try again.'],
    ['nl', '42', 'Wacht 42 seconden en probeer het opnieuw.'],
    ['en', '300', 'Wait 5 minutes and try again.'],
  ])('over the limit says in %s when to try again (%s s)', async (language, seconds, text) => {
    const { user } = await renderSignIn(
      [
        ok(state('password', { userName: 'ann' })),
        refused('bff.sign-in-rate-limited', 429, {}, { 'Retry-After': seconds }),
      ],
      { language },
    );

    await user.type(screen.getByTestId('password'), 'secret{Enter}');

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent(text);
    expect(screen.getByTestId('password')).toBeInTheDocument();
  });

  it('can be left for another account', async () => {
    const { requests, user } = await renderSignIn([
      ok(state('password', { userName: 'ann' })),
      ok(state('identifier')),
    ]);

    await user.click(screen.getByTestId('start-again'));

    expect(await screen.findByTestId('user-name')).toBeInTheDocument();
    expect(requests[1]?.url).toBe('/bff/sign-in/restart');
  });

  it('starts again when the sign-in is over', async () => {
    const { user } = await renderSignIn([
      ok(state('password', { userName: 'ann' })),
      refused('bff.sign-in-step-mismatch', 409),
      ok(state('identifier')),
    ]);

    await user.type(screen.getByTestId('password'), 'secret{Enter}');

    expect(await screen.findByTestId('user-name')).toHaveFocus();
    expect(screen.getByTestId('sign-in-problem')).toHaveTextContent('Start again');
  });
});

describe('an own password', () => {
  it('shows the rules and sends the password once it is typed twice', async () => {
    const { requests, goTo, user } = await renderSignIn([
      ok(changePassword),
      ok(state('done', { url: '/' })),
    ]);
    expect(screen.getByTestId('new-password')).toHaveAccessibleDescription(
      /At least 12 characters. At least one digit./,
    );

    await user.type(screen.getByTestId('new-password'), 'own-secret-12');
    await user.type(screen.getByTestId('repeat-password'), 'other{Enter}');
    expect(screen.getByTestId('repeat-password')).toHaveAccessibleDescription(
      /The two passwords are not the same./,
    );
    await user.clear(screen.getByTestId('repeat-password'));
    await user.type(screen.getByTestId('repeat-password'), 'own-secret-12{Enter}');

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/');
    });
    expect(requests.slice(1).map(({ url, body }) => [url, body])).toEqual([
      ['/bff/sign-in/steps/change-password', { newPassword: 'own-secret-12' }],
    ]);
  });

  it('says at the field why the server refused it', async () => {
    const { user } = await renderSignIn([
      ok(changePassword),
      refused('bff.password-refused', 400, {
        reasons: [
          { code: 'PasswordUnchanged', description: '' },
          { code: 'PasswordBreached', description: '' },
          { code: 'AppRule', description: 'Not the name of the app.' },
        ],
      }),
    ]);

    await user.type(screen.getByTestId('new-password'), 'a');
    await user.type(screen.getByTestId('repeat-password'), 'a{Enter}');

    await waitFor(() => {
      expect(screen.getByTestId('new-password')).toHaveAccessibleDescription(
        /Choose another password .* known from a data leak.* Not the name of the app\./,
      );
    });
    expect(screen.queryByTestId('sign-in-problem')).not.toBeInTheDocument();
  });
});

describe('a step of another package', () => {
  const Terms = ({ onComplete }: SignInStepProps) => (
    <button
      data-testid="accept"
      onClick={() => {
        onComplete({ isAccepted: true });
      }}
    />
  );

  it('is shown by its name and answers the server', async () => {
    const { requests, user } = await renderSignIn(
      [ok(state('terms')), ok(state('done', { url: '/' }))],
      { steps: { terms: Terms } },
    );

    await user.click(screen.getByTestId('accept'));

    expect(requests[1]).toMatchObject({
      url: '/bff/sign-in/steps/terms',
      body: { isAccepted: true },
    });
  });

  it('that is not in this build stops the sign-in', async () => {
    await renderSignIn([ok(state('terms'))]);

    expect(screen.getByTestId('sign-in-problem')).toBeInTheDocument();
  });
});
