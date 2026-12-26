import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { accountBackend, wrongPassword } from '../../../test/accountBackend.js';
import { renderAt } from '../../../test/app.js';
import { twoFactorSection } from '../../index.js';

const off = { isAvailable: true, isOn: false, hasAuthenticator: false, recoveryCodesLeft: 0 };
const on = { ...off, isOn: true, hasAuthenticator: true, recoveryCodesLeft: 9 };
const started = {
  key: 'JBSWY3DP',
  uri: 'otpauth://totp/Shop:ada?secret=JBSWY3DP',
  setUpToken: 't',
};

const open = async (answers: Parameters<typeof accountBackend>[0]) => {
  const server = accountBackend(answers);
  render(
    (await renderAt('/my-account', { fetch: server.fetch, sections: [twoFactorSection] })).element,
  );
  await screen.findByTestId('two-factor-state');
  return server;
};

const confirm = async () => {
  await userEvent.type(await screen.findByTestId('confirm-password'), 'secret');
  await userEvent.click(screen.getByTestId('confirm-password-submit'));
};

describe('The own second step', () => {
  it('is set up with the password and the first code, and shows the recovery codes once', async () => {
    const { calls } = await open({
      'GET /two-factor': off,
      'POST /two-factor/authenticator/start': started,
      'POST /two-factor/authenticator': { recoveryCodes: ['k7m2-p9xw', 'a1b2-c3d4'] },
    });

    expect(screen.queryByTestId('two-factor-turnOff')).not.toBeInTheDocument();
    await userEvent.click(screen.getByTestId('two-factor-setUp'));
    await confirm();
    expect(await screen.findByTestId('authenticator-qr')).toBeInTheDocument();
    expect(screen.getByTestId('authenticator-key')).toHaveTextContent('JBSWY3DP');
    await userEvent.type(screen.getByTestId('authenticator-code'), '492039');
    await userEvent.click(screen.getByTestId('authenticator-save'));

    expect(await screen.findByTestId('recovery-codes')).toHaveTextContent('k7m2-p9xw');
    expect(calls).toEqual([
      { path: '/two-factor/authenticator/start', body: { currentPassword: 'secret' } },
      { path: '/two-factor/authenticator', body: { setUpToken: 't', code: '492039' } },
    ]);
    await userEvent.click(screen.getByTestId('recovery-codes-close'));
    await waitFor(() => {
      expect(screen.queryByTestId('recovery-codes')).not.toBeInTheDocument();
    });
  });

  it('stays on after a wrong password', async () => {
    await open({ 'GET /two-factor': on, 'POST /two-factor/turn-off': wrongPassword });

    await userEvent.click(screen.getByTestId('two-factor-turnOff'));
    await confirm();

    await waitFor(() => {
      expect(screen.getByTestId('sign-in-change-dialog')).toHaveTextContent(
        'This password is not right.',
      );
    });
  });

  it('gets new recovery codes', async () => {
    await open({
      'GET /two-factor': on,
      'POST /two-factor/recovery-codes': { recoveryCodes: ['new1-code'] },
    });

    expect(screen.getByTestId('recovery-codes-left')).toHaveTextContent('9 recovery codes');
    await userEvent.click(screen.getByTestId('two-factor-recoveryCodes'));
    await confirm();

    expect(await screen.findByTestId('recovery-codes')).toHaveTextContent('new1-code');
  });

  it('has no recovery codes in an app without them', async () => {
    await open({ 'GET /two-factor': { ...on, recoveryCodesLeft: null } });

    expect(screen.queryByTestId('recovery-codes-left')).not.toBeInTheDocument();
    expect(screen.queryByTestId('two-factor-recoveryCodes')).not.toBeInTheDocument();
  });
});
