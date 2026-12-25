import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { acme, allPermissions, renderAt } from '../../test/app.js';

describe('The app root', () => {
  it('lets a platform administrator choose a tenant', async () => {
    render((await renderAt('/')).element);

    await userEvent.type(await screen.findByTestId('tenant-search'), 'glo');

    await waitFor(() => {
      expect(screen.queryByTestId('tenant-acme')).not.toBeInTheDocument();
    });
    expect(screen.getByTestId('tenant-globex')).toBeInTheDocument();
    expect(screen.queryByTestId('start-page')).not.toBeInTheDocument();
  });

  it.each([
    { does: 'offers to manage users', permissions: allPermissions, isOffered: true },
    { does: 'is silent about users', permissions: ['tenants.read'], isOffered: false },
  ])('$does when the page of a tenant does the same', async ({ permissions, isOffered }) => {
    const { element } = await renderAt('/', { user: { permissions } });
    const { container } = render(element);

    await screen.findByTestId('tenant-globex');

    expect(container.textContent.includes('manage its users')).toBe(isOffered);
  });

  it('is the start page of the app for everybody else', async () => {
    render((await renderAt('/', { user: { tenantId: acme.tenantId, permissions: [] } })).element);

    expect(await screen.findByTestId('start-page')).toBeInTheDocument();
    expect(screen.queryByTestId('tenant-search')).not.toBeInTheDocument();
  });
});
