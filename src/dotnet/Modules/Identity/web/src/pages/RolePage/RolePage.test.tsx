import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';
import { reader, rolesBackend, teller } from '../../../test/rolesBackend.js';

const permissions = [
  'identity.roles.read',
  'identity.roles.create',
  'identity.roles.edit',
  'identity.roles.copy',
];

const open = async (path: string, granted = permissions) => {
  const server = rolesBackend();
  const page = await renderAt(path, { fetch: server.fetch, permissions: granted });
  render(page.element);
  await screen.findByTestId('role-permissions');
  return server;
};

const rowOf = (id: string) => screen.getByTestId(`role-permissions-${id}`);

describe('The permissions of a role', () => {
  it('are a tree by module and category, with the permissions the administrator does not hold disabled', async () => {
    await open('/roles/teller');

    expect(rowOf('group:accounts')).toBeInTheDocument();
    expect(within(rowOf('group:audit')).getByRole('checkbox')).toBeDisabled();
  });

  it('are chosen per item or per group, and saved with the version that was read', async () => {
    const { changes } = await open('/roles/teller');

    await userEvent.click(within(rowOf('group:accounts.transfers')).getByRole('checkbox'));
    await userEvent.click(screen.getByTestId('role-save'));

    await waitFor(() => {
      expect(changes).toEqual([
        `PUT /roles/teller ${JSON.stringify({
          name: 'Teller',
          description: 'Works at the desk',
          permissions: ['accounts.read', 'accounts.transfers.approve', 'accounts.transfers.create'],
        })} if-match "${teller.version}"`,
      ]);
    });
  });

  it('return to the list after a save, also when the new version arrives before the list', async () => {
    const server = rolesBackend({ afterWrite: { listDelayMs: 60 } });
    const page = await renderAt('/roles/teller', { fetch: server.fetch, permissions });
    render(page.element);
    await screen.findByTestId('role-permissions');

    await userEvent.click(within(rowOf('group:accounts.transfers')).getByRole('checkbox'));
    await userEvent.click(screen.getByTestId('role-save'));

    await waitFor(() => {
      expect(page.router.state.location.pathname).toBe('/roles');
    });
  });

  it('are shown read-only for a fixed role, which can be copied', async () => {
    const { changes } = await open(`/roles/${reader.role}`);

    expect(screen.getByTestId('role-fixed')).toBeInTheDocument();
    expect(screen.getByTestId('role-name')).toHaveAttribute('readonly');
    expect(screen.queryByTestId('role-save')).not.toBeInTheDocument();
    expect(within(rowOf('group:accounts')).getByRole('checkbox')).toBeDisabled();
    await userEvent.click(screen.getByTestId('role-copy'));
    await userEvent.click(screen.getByTestId('copy-role-confirm'));

    await waitFor(() => {
      expect(changes).toEqual(['POST /roles/reader/copy {"name":"Reader (copy)"}']);
    });
  });
});

describe('A new role', () => {
  it('says at the name that another role has it', async () => {
    const taken = { messageKey: 'identity.role-name-taken', detail: 'Another role has this name.' };
    const server = rolesBackend({
      refusal: { status: 409, ...taken, fieldErrors: [{ field: 'Name', ...taken }] },
    });
    const page = await renderAt('/roles/new', { fetch: server.fetch, permissions });
    render(page.element);

    await userEvent.type(await screen.findByTestId('role-name'), 'Teller');
    await userEvent.click(within(rowOf('group:accounts')).getByRole('checkbox'));
    await userEvent.click(screen.getByTestId('role-save'));

    expect(await screen.findByTestId('role-problem')).toHaveTextContent(taken.detail);
    expect(screen.getByTestId('role-name')).toHaveAccessibleDescription(taken.detail);
  });

  it('gets a name and permissions', async () => {
    const { changes } = await open('/roles/new');

    await userEvent.type(screen.getByTestId('role-name'), 'Auditor');
    await userEvent.click(within(rowOf('group:accounts')).getByRole('checkbox'));
    await userEvent.click(screen.getByTestId('role-save'));

    await waitFor(() => {
      expect(changes).toEqual([
        'POST /roles {"name":"Auditor","description":null,"permissions":["accounts.read","accounts.transfers.approve","accounts.transfers.create"]}',
      ]);
    });
  });
});
