import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { ada, backend, bob, fullAccess, renderAt } from '../../../test/app.js';

const rowOf = async (name: string): Promise<HTMLElement> => {
  const row = within(await screen.findByTestId('users'))
    .getAllByRole('row')
    .find((candidate) => candidate.textContent.includes(name));
  if (!row) {
    throw new Error(`No row of ${name}`);
  }
  return row;
};

const select = async (name: string): Promise<void> => {
  await userEvent.click(within(await rowOf(name)).getByRole('checkbox'));
};

describe('The users', () => {
  it('shows who can sign in and when they last did', async () => {
    render((await renderAt('/users')).element);

    expect(await rowOf('Ada Lovelace')).toHaveTextContent('Active');
    expect(await rowOf('Ada Lovelace')).toHaveTextContent('2026');
    expect(await rowOf('Bob Buyer')).toHaveTextContent('Never');
    expect(screen.getByTestId('user-count')).toHaveTextContent('2 users');
  });

  it('takes the filters, sort and page of its address to the server', async () => {
    const { fetch, queries } = backend();
    const address =
      '/users?q=ada&status=blocked&role=teller&lastSignIn=NotIn90Days&sort=LastSignIn&direction=descending&page=2';
    render((await renderAt(address, { fetch })).element);

    await screen.findByTestId('users');
    expect(queries[0]).toEqual({
      search: 'ada',
      isEnabled: false,
      role: 'teller',
      lastSignIn: 'NotIn90Days',
      sort: 'LastSignIn',
      direction: 'Descending',
      page: 2,
      pageSize: 25,
    });
  });

  it('puts the chosen filters and sort in the address', async () => {
    const { element, router } = await renderAt('/users');
    render(element);

    await waitFor(async () => {
      expect(await screen.findByTestId('user-role')).toHaveTextContent('Teller');
    });
    await userEvent.selectOptions(screen.getByTestId('user-role'), 'teller');
    await userEvent.selectOptions(screen.getByTestId('user-status'), 'active');
    await userEvent.selectOptions(screen.getByTestId('user-last-sign-in'), 'In7Days');
    await waitFor(() => {
      expect(router.state.location.search).toEqual({
        role: 'teller',
        status: 'active',
        lastSignIn: 'In7Days',
      });
    });
  });
});

describe('The link to the invitations', () => {
  it.each([true, false])('is there only for who can invite: %s', async (canInvite) => {
    const { fetch } = backend({ access: { ...fullAccess, canInvite } });
    render((await renderAt('/users', { fetch })).element);
    await screen.findByTestId('user-count');

    expect(screen.queryAllByTestId('invitations')).toHaveLength(canInvite ? 1 : 0);
  });
});

describe('Blocking users', () => {
  it('blocks one user and lets them in again', async () => {
    const { fetch, switched } = backend();
    render((await renderAt('/users', { fetch })).element);

    await userEvent.click(await screen.findByTestId(`block-${ada.appUserId}`));
    const unblock = await screen.findByTestId(`unblock-${ada.appUserId}`);
    expect(unblock).toHaveAccessibleName('Unblock Ada Lovelace');
    await userEvent.click(unblock);

    await screen.findByTestId(`block-${ada.appUserId}`);
    expect(switched).toEqual([
      { action: 'disable', appUserIds: [ada.appUserId] },
      { action: 'enable', appUserIds: [ada.appUserId] },
    ]);
  });

  it('blocks the selected users at once and clears the selection', async () => {
    const { fetch, switched } = backend();
    render((await renderAt('/users', { fetch })).element);

    await screen.findByTestId('block-selected');
    expect(screen.getByTestId('block-selected')).toBeDisabled();
    await select('Ada Lovelace');
    await select('Bob Buyer');
    expect(screen.getByTestId('selected-count')).toHaveTextContent('2 selected');
    await userEvent.click(screen.getByTestId('block-selected'));

    await screen.findByTestId(`unblock-${bob.appUserId}`);
    expect(switched).toEqual([{ action: 'disable', appUserIds: [ada.appUserId, bob.appUserId] }]);
    expect(screen.getByTestId('selected-count')).toHaveTextContent('None selected');
  });

  it('says which user stayed as they were, and why', async () => {
    const refused = {
      appUserId: ada.appUserId,
      code: 'identity.last-tenant-admin',
      detail: 'This is the last tenant admin.',
    };
    render((await renderAt('/users', backend({ refused }))).element);

    await userEvent.click(await screen.findByTestId(`block-${ada.appUserId}`));

    expect(await screen.findByTestId('refused-users')).toHaveTextContent(
      'Ada Lovelace: This is the last tenant admin.',
    );
  });

  it('shows no buttons and no selection to who may only look', async () => {
    const access = { ...fullAccess, canDisable: false, canEnable: false };
    render((await renderAt('/users', backend({ access }))).element);

    expect(await rowOf('Ada Lovelace')).toBeInTheDocument();
    expect(screen.queryByTestId('block-selected')).not.toBeInTheDocument();
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument();
  });
});

describe('The menu entry', () => {
  it('shows for the right on the whole organisation, or on a unit only', async () => {
    render((await renderAt('/users', { permissions: [] })).element);

    await waitFor(() => {
      expect(screen.getByTestId('menu')).toHaveTextContent('/users');
    });
  });

  it('is hidden without the right', async () => {
    const access = { ...fullAccess, canRead: false, canDisable: false, canEnable: false };
    render((await renderAt('/users', { ...backend({ access }), permissions: [] })).element);

    await screen.findByTestId('users');
    expect(screen.getByTestId('menu')).toBeEmptyDOMElement();
  });
});
