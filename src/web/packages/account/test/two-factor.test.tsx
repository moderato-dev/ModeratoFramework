import { screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { twoFactorSteps } from '../src/two-factor/index.js';
import type { SecondStepQuestion, SetUpQuestion } from '../src/two-factor/questions.js';
import { stubPasskeys } from './passkeys.js';
import { ok, refused, renderSignIn, state } from './render.js';

const none: SecondStepQuestion = {
  hasAuthenticator: false,
  hasPasskey: false,
  hasRecoveryCodes: false,
  hasMailReset: false,
  hasPhoneReset: false,
};
const asked = (question: Partial<SecondStepQuestion>, rest: object = {}) =>
  ok(state('two-factor', { data: { ...none, ...question, ...rest } }));
const setUp = (question: Partial<SetUpQuestion> & { passkeyOptions?: string } = {}) =>
  ok(state('set-up-two-factor', { data: { canAddPasskey: false, isSetUp: false, ...question } }));
const done = () => ok(state('done', { url: '/orders' }));
const render = (...answers: Response[]) => renderSignIn(answers, { steps: twoFactorSteps });

let device: ReturnType<typeof stubPasskeys>;
beforeEach(() => {
  device = stubPasskeys();
});
afterEach(() => {
  vi.unstubAllGlobals();
});

describe('the second step', () => {
  it('sends the code of the authenticator app', async () => {
    const { requests, goTo, user } = await render(asked({ hasAuthenticator: true }), done());

    await user.type(screen.getByTestId('code'), ' 492039 ');
    await user.click(screen.getByTestId('code-submit'));

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/orders');
    });
    expect(requests[1]).toMatchObject({
      url: '/bff/sign-in/steps/two-factor',
      body: { action: 'authenticator', code: '492039' },
    });
  });

  it('offers only the ways back of the app', async () => {
    await render(asked({ hasAuthenticator: true, hasMailReset: true }));

    expect(screen.getByTestId('send-mail')).toBeInTheDocument();
    expect(screen.queryByTestId('send-phone')).not.toBeInTheDocument();
    expect(screen.queryByTestId('use-recovery-code')).not.toBeInTheDocument();
    expect(screen.queryByTestId('use-passkey')).not.toBeInTheDocument();
  });

  it('takes a recovery code, and goes back to the app', async () => {
    const { requests, user } = await render(
      asked({ hasAuthenticator: true, hasRecoveryCodes: true }),
      refused('identity.second-step-refused'),
    );

    await user.click(screen.getByTestId('use-recovery-code'));
    await user.type(screen.getByTestId('code'), 'k7m2-p9xw');
    await user.click(screen.getByTestId('code-submit'));

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('This did not work.');
    expect(requests[1]?.body).toEqual({ action: 'recovery-code', code: 'k7m2-p9xw' });
    await user.click(screen.getByTestId('use-authenticator'));
    expect(screen.getByTestId('code')).toHaveValue('');
  });

  it.each(['mail', 'phone'])('asks for the code sent by %s', async (way) => {
    const ways = { hasAuthenticator: true, hasMailReset: true, hasPhoneReset: true };
    const { requests, user } = await render(asked(ways), asked(ways, { codeSentBy: way }), setUp());

    await user.click(screen.getByTestId(`send-${way}`));
    await screen.findByTestId('use-authenticator');
    await user.type(screen.getByTestId('code'), '12345678');
    await user.click(screen.getByTestId('code-submit'));

    expect(await screen.findByTestId('set-up-authenticator')).toBeInTheDocument();
    expect(requests.slice(1).map(({ body }) => body)).toEqual([
      { action: `send-${way}` },
      { action: 'reset-code', code: '12345678' },
    ]);
  });

  it('asks the browser for the passkey', async () => {
    const { requests, goTo, user } = await render(
      asked({ hasPasskey: true }),
      asked({ hasPasskey: true }, { passkeyOptions: '{"challenge":"x"}' }),
      done(),
    );

    await user.click(screen.getByTestId('use-passkey'));

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/orders');
    });
    expect(device.get).toHaveBeenCalledWith({ publicKey: { challenge: 'x' } });
    expect(requests.slice(1).map(({ body }) => body)).toEqual([
      { action: 'ask-passkey' },
      { action: 'passkey', credential: '{"id":"known"}' },
    ]);
  });

  it('says that the user stopped the passkey', async () => {
    device.get.mockRejectedValue(new DOMException('stopped', 'NotAllowedError'));
    const { user } = await render(
      asked({ hasPasskey: true }),
      asked({ hasPasskey: true }, { passkeyOptions: '{}' }),
    );

    await user.click(screen.getByTestId('use-passkey'));

    expect(await screen.findByTestId('sign-in-problem')).toHaveTextContent('No passkey was used.');
    expect(screen.getByTestId('use-passkey')).toBeEnabled();
  });

  it('says that an old browser has no passkeys', async () => {
    vi.stubGlobal('PublicKeyCredential', undefined);
    await render(asked({ hasPasskey: true }));

    expect(screen.getByTestId('no-passkey-support')).toBeInTheDocument();
    expect(screen.queryByTestId('use-passkey')).not.toBeInTheDocument();
  });
});

describe('a new second step after a reset', () => {
  it('shows the key, takes the first code and shows the recovery codes before going on', async () => {
    const { requests, goTo, user } = await render(
      setUp(),
      setUp({ key: 'JBSWY3DP', uri: 'otpauth://totp/Shop:ada?secret=JBSWY3DP' }),
      setUp({ isSetUp: true, recoveryCodes: ['k7m2-p9xw', 'a1b2-c3d4'] }),
      done(),
    );

    await user.click(screen.getByTestId('set-up-authenticator'));
    expect(await screen.findByTestId('authenticator-qr')).toBeInTheDocument();
    expect(screen.getByTestId('authenticator-key')).toHaveTextContent('JBSWY3DP');
    await user.type(screen.getByTestId('code'), '492039');
    await user.click(screen.getByTestId('code-submit'));
    expect(await screen.findByTestId('recovery-codes')).toHaveTextContent('k7m2-p9xw');
    expect(goTo).not.toHaveBeenCalled();
    await user.click(screen.getByTestId('set-up-continue'));

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/orders');
    });
    expect(requests[2]?.body).toEqual({ action: 'authenticator', code: '492039' });
  });

  it('makes a passkey when the app has them', async () => {
    const { requests, user } = await render(
      setUp({ canAddPasskey: true }),
      setUp({ canAddPasskey: true, passkeyOptions: '{"challenge":"y"}' }),
      setUp({ isSetUp: true, recoveryCodes: [] }),
    );

    await user.click(screen.getByTestId('set-up-passkey'));

    expect(await screen.findByTestId('set-up-continue')).toBeInTheDocument();
    expect(screen.queryByTestId('recovery-codes')).not.toBeInTheDocument();
    expect(requests[2]?.body).toEqual({ action: 'passkey', credential: '{"id":"made"}' });
  });
});

describe('signing in with a passkey', () => {
  it('needs no user name', async () => {
    const { requests, goTo, user } = await renderSignIn(
      [
        ok(state('identifier', { hasPasskeys: true })),
        ok(state('identifier', { hasPasskeys: true, data: { options: '{"challenge":"z"}' } })),
        done(),
      ],
      { search: '?returnUrl=%2Forders' },
    );

    await user.click(screen.getByTestId('sign-in-passkey'));

    await waitFor(() => {
      expect(goTo).toHaveBeenCalledWith('/orders');
    });
    expect(requests.slice(1)).toMatchObject([
      { url: '/bff/sign-in/passkey/options', body: { returnUrl: '/orders' } },
      { url: '/bff/sign-in/passkey', body: { credential: '{"id":"known"}' } },
    ]);
  });

  it('is not there when the app has none, or the browser', async () => {
    await renderSignIn([ok(state('identifier'))]);
    expect(screen.queryByTestId('sign-in-passkey')).not.toBeInTheDocument();
  });
});
