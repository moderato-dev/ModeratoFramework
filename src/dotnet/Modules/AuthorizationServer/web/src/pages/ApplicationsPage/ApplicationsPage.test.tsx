import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { allPermissions, backend, renderAt } from '../../../test/app.js';

const read = 'authorization-server.connections.read';

describe('The applications of an organisation', () => {
  it('lists what each application may do and as whom, and which one nobody checked', async () => {
    render((await renderAt('/applications')).element);

    const connections = await screen.findByTestId('connections');
    await waitFor(() => {
      expect(connections).toHaveTextContent('Assistant');
    });
    expect(connections).toHaveTextContent('Ada');
    expect(connections).toHaveTextContent('read, propose');
    expect(connections).toHaveTextContent('Not verified');
    expect(connections).toHaveTextContent('mcp-1234');
    expect(await screen.findByTestId('applications')).toHaveTextContent('AI product');
    expect(await screen.findByTestId('personal-keys')).toHaveTextContent('Factory');
  });

  it('ends one connection', async () => {
    const { fetch, changes } = backend();
    render((await renderAt('/applications', { fetch })).element);

    await userEvent.click(await screen.findByTestId('end-c1'));

    await waitFor(() => {
      expect(changes()).toMatchObject([{ method: 'DELETE', path: '/connections/c1' }]);
    });
  });

  it('asks before it ends every connection of an application', async () => {
    const { fetch, changes } = backend();
    render((await renderAt('/applications', { fetch })).element);

    await userEvent.click(await screen.findByTestId('end-all-mcp-1234'));
    expect(screen.getByTestId('confirm-dialog')).toHaveTextContent('1 connection loses access');
    expect(changes()).toEqual([]);
    await userEvent.click(screen.getByTestId('confirm'));

    await waitFor(() => {
      expect(changes()).toMatchObject([
        { method: 'POST', path: '/connections/end', body: { clientId: 'mcp-1234' } },
      ]);
    });
    await waitFor(() => {
      expect(screen.queryByTestId('confirm-dialog')).not.toBeInTheDocument();
    });
  });

  it('shows why an end was refused and keeps the question open', async () => {
    render(
      (await renderAt('/applications', { fetch: backend({ isRefused: true }).fetch })).element,
    );

    await userEvent.click(await screen.findByTestId('revoke-k1'));
    await userEvent.click(screen.getByTestId('confirm'));

    expect(
      await within(screen.getByTestId('confirm-dialog')).findByTestId('confirm-problem'),
    ).toBeInTheDocument();
  });

  it('shows the connections of one application, from the address', async () => {
    const { fetch, calls } = backend();
    render((await renderAt('/applications?clientId=mcp-1234', { fetch })).element);

    await screen.findByTestId('connections');

    await waitFor(() => {
      expect(
        calls.some((call) => call.path === '/connections' && call.search.includes('mcp-1234')),
      ).toBe(true);
    });
  });

  it('gives an admin who may only read no buttons and no settings', async () => {
    render((await renderAt('/applications', { permissions: [read] })).element);

    await waitFor(() => {
      expect(screen.getByTestId('connections')).toHaveTextContent('Assistant');
    });
    expect(screen.queryByTestId('end-c1')).not.toBeInTheDocument();
    expect(screen.queryByTestId('mcp-clients-policy')).not.toBeInTheDocument();
  });

  it('has no list of keys when nobody has one', async () => {
    render((await renderAt('/applications', { fetch: backend({ keys: [] }).fetch })).element);

    await waitFor(() => {
      expect(screen.getByTestId('connections')).toHaveTextContent('Assistant');
    });
    expect(screen.queryByTestId('personal-keys')).not.toBeInTheDocument();
  });

  it('asks the platform for those of every organisation, and shows which one', async () => {
    const { fetch, calls } = backend();
    render(
      (await renderAt('/platform-applications', { fetch, permissions: allPermissions })).element,
    );

    await waitFor(() => {
      expect(screen.getByTestId('connections')).toHaveTextContent('Acme');
    });
    expect(calls.every((call) => call.path.startsWith('/platform/'))).toBe(true);
  });
});
