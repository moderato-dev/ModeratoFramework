import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { acme, globex, renderAt } from '../../test/app.js';

describe('The tenant switcher', () => {
  it('shows the open tenant and goes to another one', async () => {
    const { element, router } = await renderAt(`/tenants/${acme.tenantId}`);
    render(element);
    await waitFor(() => {
      expect(screen.getByTestId('tenant-switcher')).toHaveValue('Acme Events');
    });

    await userEvent.clear(screen.getByTestId('tenant-switcher'));
    await userEvent.type(screen.getByTestId('tenant-switcher'), 'Globex');
    await waitFor(() => {
      expect(screen.getByRole('listbox')).toHaveTextContent('Globex Live');
    });
    await userEvent.keyboard('{ArrowDown}{Enter}');

    await waitFor(() => {
      expect(router.state.location.pathname).toBe(`/tenants/${globex.tenantId}`);
    });
    expect(await screen.findByTestId('tenant-suspended')).toBeInTheDocument();
    await waitFor(() => {
      expect(screen.getByTestId('tenant-switcher')).toHaveValue('Globex Live');
    });
  });

  it('never offers the organisations of the previous search', async () => {
    render((await renderAt(`/tenants/${acme.tenantId}`)).element);
    await waitFor(() => {
      expect(screen.getByTestId('tenant-switcher')).toHaveValue('Acme Events');
    });
    await userEvent.click(screen.getByTestId('tenant-switcher'));
    await waitFor(() => {
      expect(screen.getByRole('listbox')).toHaveTextContent('Globex Live');
    });

    await userEvent.type(screen.getByTestId('tenant-switcher'), 'x');

    expect(screen.getByRole('listbox')).not.toHaveTextContent('Globex Live');
  });

  it('is not there for a user of a tenant', async () => {
    render((await renderAt('/', { user: { tenantId: acme.tenantId } })).element);

    await screen.findByTestId('start-page');
    expect(screen.queryByTestId('tenant-switcher')).not.toBeInTheDocument();
  });
});
