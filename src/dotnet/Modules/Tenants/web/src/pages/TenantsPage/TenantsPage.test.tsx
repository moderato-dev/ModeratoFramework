import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('The tenant list', () => {
  it('shows every tenant, a suspended one as such', async () => {
    render((await renderAt('/tenants')).element);

    expect(await screen.findByTestId('tenant-count')).toHaveTextContent('2 organisations');
    expect(screen.getByTestId('tenant-globex').closest('tr')).toHaveTextContent('Suspended');
    expect(screen.getByTestId('tenant-acme').closest('tr')).toHaveTextContent('Active');
  });

  it('searches and filters through the URL', async () => {
    const { element, router } = await renderAt('/tenants');
    render(element);

    await userEvent.type(await screen.findByTestId('tenant-search'), 'acme');
    await waitFor(() => {
      expect(screen.getByTestId('tenant-count')).toHaveTextContent('1 organisation');
    });
    await userEvent.selectOptions(screen.getByTestId('tenant-status'), 'suspended');
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ q: 'acme', status: 'suspended' });
    });

    await waitFor(() => {
      expect(screen.getByTestId('tenant-count')).toHaveTextContent('No organisations');
    });
  });

  it('opens a tenant', async () => {
    render((await renderAt('/tenants')).element);

    await userEvent.click(await screen.findByTestId('tenant-acme'));

    expect(await screen.findByTestId('user-count')).toHaveTextContent('1 user');
  });
});
