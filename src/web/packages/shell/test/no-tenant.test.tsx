import type { UiComponents } from '@moderato-dev/ui-contracts';
import { render, screen } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import {
  createBffAuth,
  createShellQueryClient,
  parseRuntimeConfig,
  ShellProvider,
} from '../src/index.js';
import { testComponents } from './ui.js';

const components = {
  ...testComponents,
  Alert: ({
    testId,
    title,
    children,
  }: {
    testId?: string;
    title?: string;
    children: ReactNode;
  }) => (
    <div role="status" data-testid={testId}>
      <strong>{title}</strong>
      {children}
    </div>
  ),
  ToastProvider: ({ children }: { children: ReactNode }) => children,
} as unknown as UiComponents;

const renderAs = (user: { tenantId?: string; tenantSlug?: string; isTenantMissing?: boolean }) =>
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={createBffAuth({
        bffBaseUrl: '',
        fetch: () =>
          Promise.resolve(
            Response.json({
              sub: 'u-1',
              name: 'An',
              permissions: [],
              logoutUrl: '/bff/logout',
              ...user,
            }),
          ),
      })}
      queryClient={createShellQueryClient()}
      components={components}
      navigate={() => undefined}
    >
      <p data-testid="page">page</p>
    </ShellProvider>,
  );

describe('A signed-in user without a tenant', () => {
  it('reads above the page that the account has no organisation', async () => {
    renderAs({ isTenantMissing: true });

    expect((await screen.findByTestId('no-tenant')).textContent).toContain(
      'Your account is not linked to an organisation',
    );
    expect(screen.getByTestId('page')).toBeTruthy();
  });

  it('sees no message in an app where users have no tenant', async () => {
    renderAs({});

    await screen.findByTestId('page');

    expect(screen.queryByTestId('no-tenant')).toBeNull();
  });

  it('sees no message with a tenant', async () => {
    renderAs({ tenantId: '0193f000-0000-7000-8000-00000000000a', tenantSlug: 'acme' });

    await screen.findByTestId('page');

    expect(screen.queryByTestId('no-tenant')).toBeNull();
  });
});
