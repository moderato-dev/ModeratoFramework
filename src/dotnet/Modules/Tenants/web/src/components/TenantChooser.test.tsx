import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { acme, renderAt } from '../../test/app.js';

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

  it('is the start page of the app for everybody else', async () => {
    render((await renderAt('/', { user: { tenantId: acme.tenantId, permissions: [] } })).element);

    expect(await screen.findByTestId('start-page')).toBeInTheDocument();
    expect(screen.queryByTestId('tenant-search')).not.toBeInTheDocument();
  });
});
