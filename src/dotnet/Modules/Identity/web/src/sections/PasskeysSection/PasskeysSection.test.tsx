import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { accountBackend } from '../../../test/accountBackend.js';
import { renderAt } from '../../../test/app.js';
import { passkeysSection } from '../../index.js';

const laptop = { passkeyId: 'p1', name: 'Laptop', addedAt: '2026-12-24T09:30:00+00:00' };
const own = { isAvailable: true, isSecondStep: false, passkeys: [laptop] };
const started = { options: '{"challenge":"x"}', setUpToken: 't' };

const create = vi.fn<(options: object) => Promise<object>>();
beforeEach(() => {
  create.mockReset().mockResolvedValue({ id: 'made' });
  vi.stubGlobal('PublicKeyCredential', { parseCreationOptionsFromJSON: (json: unknown) => json });
  Object.defineProperty(navigator, 'credentials', { value: { create }, configurable: true });
});
afterEach(() => {
  vi.unstubAllGlobals();
});

const open = async (answers: Parameters<typeof accountBackend>[0]) => {
  const server = accountBackend({ 'GET /passkeys': own, ...answers });
  render(
    (await renderAt('/my-account', { fetch: server.fetch, sections: [passkeysSection] })).element,
  );
  await screen.findByTestId('passkeys');
  return server;
};

const add = async () => {
  await userEvent.click(screen.getByTestId('passkey-add'));
  await userEvent.type(await screen.findByTestId('passkey-name'), 'Phone');
  await userEvent.type(screen.getByTestId('confirm-password'), 'secret');
  await userEvent.click(screen.getByTestId('confirm-password-submit'));
};

describe('The own passkeys', () => {
  it('are added by the browser after the password', async () => {
    const { calls } = await open({
      'POST /passkeys/start': started,
      'POST /passkeys': { recoveryCodes: [] },
    });

    await add();

    await waitFor(() => {
      expect(screen.queryByTestId('sign-in-change-dialog')).not.toBeInTheDocument();
    });
    expect(create).toHaveBeenCalledWith({ publicKey: { challenge: 'x' } });
    expect(calls).toEqual([
      { path: '/passkeys/start', body: { currentPassword: 'secret' } },
      { path: '/passkeys', body: { setUpToken: 't', credential: '{"id":"made"}', name: 'Phone' } },
    ]);
  });

  it('show the recovery codes when they turned the second step on', async () => {
    await open({
      'POST /passkeys/start': started,
      'POST /passkeys': { recoveryCodes: ['k7m2-p9xw'] },
    });

    await add();

    expect(await screen.findByTestId('recovery-codes')).toHaveTextContent('k7m2-p9xw');
  });

  it('are not added when the user stops the browser', async () => {
    create.mockRejectedValue(new DOMException('stopped', 'NotAllowedError'));
    const { calls } = await open({ 'POST /passkeys/start': started });

    await add();

    expect(await screen.findByTestId('passkey-stopped')).toBeInTheDocument();
    expect(calls).toHaveLength(1);
  });

  it('are removed after the password', async () => {
    const { calls } = await open({
      'POST /passkeys/p1/remove': () => new Response(null, { status: 204 }),
    });

    await userEvent.click(screen.getByTestId('passkey-remove-p1'));
    await userEvent.type(await screen.findByTestId('confirm-password'), 'secret');
    await userEvent.click(screen.getByTestId('confirm-password-submit'));

    await waitFor(() => {
      expect(calls).toEqual([{ path: '/passkeys/p1/remove', body: { currentPassword: 'secret' } }]);
    });
  });
});
