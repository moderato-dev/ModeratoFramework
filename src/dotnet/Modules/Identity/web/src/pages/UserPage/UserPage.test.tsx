import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { ada, fullAccess, renderAt } from '../../../test/app.js';
import {
  antwerp,
  externalAda,
  externalRoles,
  localAda,
  openSession,
  otherUser,
  userBackend,
} from '../../../test/userBackend.js';

const address = `/users/${ada.appUserId}`;

const open = async (tab: string, options: Parameters<typeof userBackend>[0] = {}) => {
  const server = userBackend(options);
  const page = await renderAt(tab === 'profile' ? address : `${address}?tab=${tab}`, server);
  render(page.element);
  await screen.findByTestId('user-tabs');
  return { ...server, router: page.router };
};

describe('The tabs of a user', () => {
  it('open from the address, and put the chosen one there', async () => {
    const { router } = await open('history');

    expect(await screen.findByTestId('sign-in-history')).toHaveTextContent('Ended');
    await userEvent.click(screen.getAllByRole('tab')[0] as HTMLElement);

    expect(await screen.findByTestId('profile')).toHaveTextContent('ada@example.com');
    expect(router.state.location.search).toEqual({});
    await userEvent.click(screen.getAllByRole('tab')[2] as HTMLElement);
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ tab: 'roles' });
    });
  });

  it('are only the ones the administrator may see', async () => {
    const access = { ...fullAccess, canReadRoles: false, canReadSessions: false };
    await open('roles', { access });

    expect(screen.getAllByRole('tab').map((tab) => tab.textContent)).toEqual([
      'Profile',
      'Sign-in methods',
    ]);
    expect(screen.getByTestId('profile')).toBeInTheDocument();
  });
});

describe('The profile of a user', () => {
  it('can be changed for a local account', async () => {
    const { changes } = await open('profile');

    expect(screen.getByTestId('profile-save')).toBeDisabled();
    await userEvent.clear(screen.getByTestId('profile-name'));
    await userEvent.type(screen.getByTestId('profile-name'), 'Ada King');
    await userEvent.click(screen.getByTestId('profile-save'));

    await waitFor(() => {
      expect(changes).toEqual(['PUT /users/ada {"displayName":"Ada King"}']);
    });
  });

  it('is read-only for an external user, who can still be blocked', async () => {
    const { changes } = await open('profile', { user: externalAda });

    expect(screen.getByTestId('external-profile')).toHaveTextContent('identity provider');
    expect(screen.queryByTestId('profile-name')).not.toBeInTheDocument();
    await userEvent.click(screen.getByTestId(`block-${ada.appUserId}`));

    await waitFor(() => {
      expect(changes).toEqual([`POST /users/disable {"appUserIds":["${ada.appUserId}"]}`]);
    });
  });

  it('offers no block button on the own account', async () => {
    await open('profile', { user: { ...localAda, isOwnAccount: true } });

    expect(screen.queryByTestId(`block-${ada.appUserId}`)).not.toBeInTheDocument();
  });
});

describe('A one-time password', () => {
  it('shows once, after a confirmation', async () => {
    const { changes } = await open('sign-in-methods');

    await userEvent.click(screen.getByTestId('set-one-time-password'));
    expect(changes).toEqual([]);
    await userEvent.click(await screen.findByTestId('one-time-password-confirm'));

    expect(await screen.findByTestId('one-time-password')).toHaveTextContent('Kx7-mPq2-Rt9w');
    expect(changes).toEqual(['POST /users/ada/one-time-password']);
    await userEvent.click(screen.getByTestId('one-time-password-close'));
    await waitFor(() => {
      expect(screen.queryByTestId('one-time-password')).not.toBeInTheDocument();
    });
  });

  it('is not offered for an external user', async () => {
    await open('sign-in-methods', { user: externalAda });

    expect(screen.getByTestId('sign-in-methods')).toHaveTextContent('Company account');
    expect(screen.queryByTestId('set-one-time-password')).not.toBeInTheDocument();
  });
});

describe('The second step of a user', () => {
  const withSecondStep = { ...localAda, hasTwoFactor: true };

  it('is reset after a confirmation', async () => {
    const { changes } = await open('sign-in-methods', { user: withSecondStep });

    expect(screen.getByTestId('sign-in-methods')).toHaveTextContent('Second step');
    await userEvent.click(screen.getByTestId('reset-two-factor'));
    expect(changes).toEqual([]);
    await userEvent.click(await screen.findByTestId('reset-two-factor-confirm'));

    await waitFor(() => {
      expect(changes).toEqual(['POST /users/ada/two-factor/reset']);
    });
  });

  it('names a user without a name by the e-mail address, in the title and the dialog', async () => {
    await open('sign-in-methods', { user: { ...withSecondStep, displayName: '' } });

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('ada@example.com');
    await userEvent.click(screen.getByTestId('reset-two-factor'));
    expect(await screen.findByTestId('reset-two-factor-dialog')).toHaveTextContent(
      'Reset the second step of ada@example.com',
    );
  });

  it.each([
    ['without the permission', { access: { ...fullAccess, canResetTwoFactor: false } }],
    ['on the own account', { user: { ...withSecondStep, isOwnAccount: true } }],
    ['when it is off', { user: localAda }],
  ])('is not reset %s', async (_, options) => {
    await open('sign-in-methods', { user: withSecondStep, ...options });

    expect(screen.queryByTestId('reset-two-factor')).not.toBeInTheDocument();
  });
});

describe('The logins of a user', () => {
  const twoLogins = {
    ...externalAda,
    logins: [...externalAda.logins, { loginId: 'l2', scheme: 'oidc', displayName: 'Private' }],
  };

  it('are removed after a confirmation', async () => {
    const { changes } = await open('sign-in-methods', { user: twoLogins });

    await userEvent.click(screen.getByTestId('remove-login-l2'));
    await userEvent.click(await screen.findByTestId('remove-login-confirm'));

    await waitFor(() => {
      expect(changes).toEqual(['DELETE /users/ada/logins/l2']);
    });
  });

  it('keep the last one', async () => {
    await open('sign-in-methods', { user: externalAda });

    expect(screen.queryByTestId('remove-login-l1')).not.toBeInTheDocument();
  });

  it('names a user without a name by the e-mail address in the merge dialog', async () => {
    await open('sign-in-methods', { user: { ...externalAda, displayName: '' } });

    await userEvent.click(screen.getByTestId('merge-users'));
    expect(await screen.findByTestId('merge-users-dialog')).toHaveTextContent('ada@example.com');
  });

  it('move to this user when another one is merged into it', async () => {
    const { changes } = await open('sign-in-methods', { user: externalAda });

    await userEvent.click(screen.getByTestId('merge-users'));
    await userEvent.click(await screen.findByTestId('merge-users-confirm'));
    expect(changes).toEqual([]);
    await userEvent.type(screen.getByTestId('merge-user'), 'Ada');
    await waitFor(() => {
      expect(screen.getByRole('listbox')).toHaveTextContent('Ada L.');
    });
    await userEvent.keyboard('{ArrowDown}{Enter}');
    await userEvent.click(screen.getByTestId('merge-users-confirm'));

    await waitFor(() => {
      expect(changes).toEqual([
        `POST /users/ada/merge {"mergedAppUserId":"${otherUser.appUserId}"}`,
      ]);
    });
  });

  it('are only shown to who may not change them', async () => {
    await open('sign-in-methods', {
      user: twoLogins,
      access: { ...fullAccess, canRemoveLogins: false, canMerge: false },
    });

    expect(screen.queryByTestId('remove-login-l2')).not.toBeInTheDocument();
    expect(screen.queryByTestId('merge-users')).not.toBeInTheDocument();
  });
});

describe('The roles of a user', () => {
  it('say where every permission comes from', async () => {
    await open('roles');

    expect(await screen.findByTestId('user-roles')).toHaveTextContent('Default');
    expect(screen.getByTestId('user-permissions')).toHaveTextContent('Reader (Everywhere)');
    expect(screen.getByTestId('user-permissions')).toHaveTextContent('Teller (Antwerp)');
  });

  it('are given everywhere, or on a unit', async () => {
    const { changes } = await open('roles');

    await userEvent.selectOptions(await screen.findByTestId('give-role'), 'auditor');
    expect(screen.queryByTestId('give-role-unit')).not.toBeInTheDocument();
    await userEvent.click(screen.getByTestId('give-role-submit'));
    await waitFor(() => {
      expect(changes).toEqual(['PUT /users/ada/roles/auditor']);
    });

    await userEvent.selectOptions(screen.getByTestId('give-role'), 'teller');
    await userEvent.type(await screen.findByTestId('give-role-unit'), 'Ant');
    await waitFor(() => {
      expect(screen.getByRole('listbox')).toHaveTextContent('Antwerp');
    });
    await userEvent.keyboard('{ArrowDown}{Enter}');
    await userEvent.click(screen.getByTestId('give-role-submit'));
    await waitFor(() => {
      expect(changes[1]).toBe(`PUT /users/ada/roles/teller?unitId=${antwerp}`);
    });
  });

  it('ask for a unit when the role counts nowhere else', async () => {
    const { changes } = await open('roles');

    await userEvent.selectOptions(await screen.findByTestId('give-role'), 'teller');
    await userEvent.click(screen.getByTestId('give-role-submit'));

    expect(await screen.findByRole('alert')).toHaveTextContent('Choose a unit.');
    expect(changes).toEqual([]);
  });

  it('are taken away, or the refusal says why not', async () => {
    const detail = 'This is the last tenant admin.';
    const refusal = { status: 422, code: 'identity.last-tenant-admin', detail };
    const { changes } = await open('roles', { refusal });

    await userEvent.click(await screen.findByTestId(`remove-teller@${antwerp}`));

    expect(await screen.findByTestId('remove-role-problem')).toHaveTextContent(detail);
    expect(changes).toEqual([`DELETE /users/ada/roles/teller?unitId=${antwerp}`]);
  });

  it('are read-only when they come from the identity provider', async () => {
    await open('roles', { roles: externalRoles });

    const notice = await screen.findByTestId('external-roles');
    expect(notice).toHaveTextContent('12/24/2026');
    expect(notice).toHaveTextContent('12/25/2026');
    expect(screen.queryByTestId('give-role')).not.toBeInTheDocument();
    expect(screen.queryByTestId('remove-admin')).not.toBeInTheDocument();
    expect(screen.getByTestId('user-permissions')).toHaveTextContent(
      'Admin (Everywhere), from the identity provider',
    );
  });
});

describe('The sessions of a user', () => {
  it('are the open ones, ended one by one or all at once', async () => {
    const { changes, sessionQueries } = await open('sessions');

    await screen.findByTestId(`end-${openSession.userSessionId}`);
    expect(screen.getByTestId('sessions')).toHaveTextContent('Chrome, Windows');
    expect(sessionQueries[0]).toContain('isOpen=true');
    await userEvent.click(screen.getByTestId(`end-${openSession.userSessionId}`));
    await waitFor(() => {
      expect(screen.getByTestId('end-sessions')).toBeEnabled();
    });
    await userEvent.click(screen.getByTestId('end-sessions'));

    await waitFor(() => {
      expect(changes).toEqual([
        `DELETE /users/ada/sessions/${openSession.userSessionId}`,
        'DELETE /users/ada/sessions',
      ]);
    });
  });

  it('cannot be ended without the right', async () => {
    await open('sessions', { access: { ...fullAccess, canEndSessions: false } });

    await screen.findByTestId('sessions');
    expect(screen.queryByTestId('end-sessions')).not.toBeInTheDocument();
    expect(screen.queryByTestId(`end-${openSession.userSessionId}`)).not.toBeInTheDocument();
  });
});
