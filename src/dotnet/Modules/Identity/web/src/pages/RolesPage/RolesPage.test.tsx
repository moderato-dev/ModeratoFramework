import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';
import { reader, rolesBackend } from '../../../test/rolesBackend.js';

const allRoles = [
  'identity.roles.read',
  'identity.roles.create',
  'identity.roles.copy',
  'identity.roles.edit',
  'identity.roles.delete',
  'identity.roles.disable',
  'identity.roles.enable',
  'identity.roles.set-default',
];

const open = async (options: Parameters<typeof rolesBackend>[0] = {}, permissions = allRoles) => {
  const server = rolesBackend(options);
  const page = await renderAt('/roles', { fetch: server.fetch, permissions });
  render(page.element);
  await screen.findByTestId('roles');
  return server;
};

describe('The roles', () => {
  it('list fixed roles as read-only: they can only be copied', async () => {
    await open();

    expect(screen.getByTestId('roles')).toHaveTextContent('Fixed');
    expect(screen.getByTestId('copy-reader')).toBeInTheDocument();
    expect(screen.queryByTestId('delete-reader')).not.toBeInTheDocument();
    expect(screen.getByTestId('delete-teller')).toBeInTheDocument();
    expect(screen.getByTestId('new-role')).toBeInTheDocument();
  });

  it('can be copied to an own role', async () => {
    const { changes } = await open();

    await userEvent.click(screen.getByTestId('copy-reader'));
    expect(screen.getByTestId('copy-role-name')).toHaveValue('Reader (copy)');
    await userEvent.click(screen.getByTestId('copy-role-confirm'));

    await waitFor(() => {
      expect(changes).toEqual(['POST /roles/reader/copy {"name":"Reader (copy)"}']);
    });
  });

  it('can be switched off and deleted', async () => {
    const { changes } = await open();

    await userEvent.click(screen.getByTestId('disable-teller'));
    await userEvent.click(screen.getByTestId('delete-teller'));

    await waitFor(() => {
      expect(changes).toEqual(['POST /roles/teller/disable', 'DELETE /roles/teller']);
    });
  });

  it('show without own roles that the app has fixed roles only, and nothing to copy or create', async () => {
    await open({ hasOwnRoles: false, roles: [reader] });

    expect(screen.getByTestId('roles-fixed-only')).toBeInTheDocument();
    expect(screen.queryByTestId('copy-reader')).not.toBeInTheDocument();
    expect(screen.queryByTestId('new-role')).not.toBeInTheDocument();
  });

  it('only offer what the administrator may do', async () => {
    await open({}, ['identity.roles.read']);

    expect(screen.queryByTestId('copy-reader')).not.toBeInTheDocument();
    expect(screen.queryByTestId('delete-teller')).not.toBeInTheDocument();
    expect(screen.queryByTestId('new-role')).not.toBeInTheDocument();
  });
});

describe('A default role', () => {
  it('asks first, with the number of users who get it, and sends that number', async () => {
    const { changes } = await open({ defaultUsers: 12 });

    await userEvent.click(screen.getByTestId('default-teller'));
    expect(await screen.findByTestId('default-role-users')).toHaveTextContent(
      '12 existing users get Teller',
    );
    expect(changes).toEqual([]);
    await userEvent.click(screen.getByTestId('default-role-confirm'));

    await waitFor(() => {
      expect(changes).toEqual(['POST /roles/teller/default {"confirmedUsers":12}']);
    });
  });
});
