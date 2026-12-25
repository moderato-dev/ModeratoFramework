import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { backend, key, renderAt } from '../../test/app.js';

describe('The applications and keys on the account page', () => {
  it('ends a connection of the user, who needs no permission for it', async () => {
    const { fetch, changes } = backend();
    render((await renderAt('/my-account', { fetch, permissions: [] })).element);

    await userEvent.click(await screen.findByTestId('end-c1'));

    await waitFor(() => {
      expect(changes()).toMatchObject([{ method: 'DELETE', path: '/account/connections/c1' }]);
    });
  });

  it('revokes a personal key after a question', async () => {
    const { fetch, changes } = backend();
    render((await renderAt('/my-account', { fetch, permissions: [] })).element);

    await userEvent.click(await screen.findByTestId('revoke-k1'));
    expect(changes()).toEqual([]);
    await userEvent.click(screen.getByTestId('confirm'));

    await waitFor(() => {
      expect(changes()).toMatchObject([{ method: 'DELETE', path: '/account/personal-keys/k1' }]);
    });
  });

  it('shows the units a key is limited to, and that another key has none', async () => {
    const { fetch } = backend({
      keys: [
        { ...key, unitNames: ['Core', 'Labs'] },
        { ...key, personalKeyId: 'k2', name: 'Open' },
      ],
    });
    render((await renderAt('/my-account', { fetch, permissions: [] })).element);

    const table = await screen.findByTestId('personal-keys');
    await waitFor(() => {
      expect(table).toHaveTextContent('Core, Labs');
    });
    expect(table).toHaveTextContent('Every unit');
  });

  it('shows why a connection could not be ended', async () => {
    const { fetch } = backend({ isRefused: true });
    render((await renderAt('/my-account', { fetch, permissions: [] })).element);

    await userEvent.click(await screen.findByTestId('end-c1'));

    expect(await screen.findByTestId('connections-problem')).toBeInTheDocument();
  });
});
