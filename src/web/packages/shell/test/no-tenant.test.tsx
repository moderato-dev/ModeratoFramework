import { fireEvent, render, screen } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  createBffAuth,
  createShellQueryClient,
  parseRuntimeConfig,
  ShellProvider,
} from '../src/index.js';

const renderAs = (
  user: {
    permissions?: string[];
    tenantId?: string;
    tenantSlug?: string;
    isTenantMissing?: boolean;
  },
  { noTenantPage, assign }: { noTenantPage?: ReactNode; assign?: (url: string) => void } = {},
) =>
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={createBffAuth({
        bffBaseUrl: '',
        ...(assign ? { assign } : {}),
        fetch: () =>
          Promise.resolve(
            Response.json({
              sub: 'u-1',
              name: 'An',
              permissions: [],
              logoutUrl: '/bff/logout?sid=1',
              ...user,
            }),
          ),
      })}
      queryClient={createShellQueryClient()}
      navigate={() => undefined}
      {...(noTenantPage === undefined ? {} : { noTenantPage })}
    >
      <p data-testid="page">page</p>
    </ShellProvider>,
  );

describe('A signed-in user without a tenant', () => {
  it('gets a page that says so instead of the app, and can sign out', async () => {
    const assign = vi.fn();
    renderAs({ isTenantMissing: true }, { assign });

    expect((await screen.findByTestId('no-tenant')).textContent).toContain(
      'You do not belong to an organisation yet',
    );
    expect(screen.queryByTestId('page')).toBeNull();
    fireEvent.click(screen.getByTestId('no-tenant-sign-out'));
    expect(assign).toHaveBeenCalledWith('/bff/logout?sid=1&returnUrl=%2F');
  });

  it('gets the page of the app, such as one to create an organisation', async () => {
    renderAs({ isTenantMissing: true }, { noTenantPage: <p data-testid="own-page">create one</p> });

    await screen.findByTestId('own-page');
    expect(screen.queryByTestId('page')).toBeNull();
  });

  it.each([
    ['is a user of the platform', { isTenantMissing: true, permissions: ['tenants.read'] }, {}],
    ['is handled by the routes of the app', { isTenantMissing: true }, { noTenantPage: false }],
    ['uses an app where users have no tenant', {}, {}],
    ['has a tenant', { tenantId: '0193f000-0000-7000-8000-00000000000a', tenantSlug: 'acme' }, {}],
  ])('sees the app when the user %s', async (_, user, options) => {
    renderAs(user, options);

    await screen.findByTestId('page');
    expect(screen.queryByTestId('no-tenant')).toBeNull();
  });
});
