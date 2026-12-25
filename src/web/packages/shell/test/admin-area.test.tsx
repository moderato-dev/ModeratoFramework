import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { adminArea, useNavigation, type AdminPart } from '../src/index.js';
import { testApp } from '../src/testing.js';

const users: AdminPart = {
  id: 'users',
  label: 'Members',
  description: { label: 'Who belongs here' },
  to: '/users',
  permission: 'identity.users.read',
};
const roles: AdminPart = {
  id: 'roles',
  label: 'Roles',
  to: '/roles',
  permission: (granted) => granted.has('identity.roles.read'),
};
function renderAt(
  path: string,
  permissions: string[],
  parts: readonly AdminPart[] = [users, roles],
) {
  const features = [adminArea(parts)];
  const Layout = ({ children }: { children: React.ReactNode }) => (
    <>
      <p data-testid="navigation">{useNavigation(features).map(({ to }) => `${to} `)}</p>
      {children}
    </>
  );
  const app = testApp({ features, fetch: vi.fn(), path, layout: Layout, user: { permissions } });
  render(app.element);
}

describe('An admin area', () => {
  it('lists the parts in the order of the app, each linking to its own screen', async () => {
    renderAt('/admin', ['identity.users.read', 'identity.roles.read']);

    expect(await screen.findByTestId('admin-users')).toHaveTextContent('Members');
    expect(screen.getByTestId('admin-users')).toHaveTextContent('Who belongs here');
    expect(screen.getByTestId('admin-users-open')).toHaveAttribute('href', '/users');
    expect(screen.getByTestId('admin-roles-open')).toHaveAttribute('href', '/roles');
  });

  it('shows an admin only the parts they have the right for', async () => {
    renderAt('/admin', ['identity.roles.read']);

    expect(await screen.findByTestId('admin-roles')).toBeInTheDocument();
    expect(screen.queryByTestId('admin-users')).not.toBeInTheDocument();
  });

  it('says so when nothing is left for the admin, and leaves the navigation', async () => {
    renderAt('/admin', []);

    expect(await screen.findByTestId('admin-empty')).toBeInTheDocument();
    expect(screen.getByTestId('navigation')).not.toHaveTextContent('/admin');
  });

  it('is in the navigation of whoever may open one part', async () => {
    renderAt('/admin', ['identity.users.read']);

    await screen.findByTestId('admin-users');
    expect(screen.getByTestId('navigation')).toHaveTextContent('/admin');
  });

  it('asks the server for a right the admin has on this unit only', async () => {
    const unitUsers: AdminPart = {
      ...users,
      permission: 'identity.users.read',
      isAllowed: () => Promise.resolve(true),
    };
    const refused: AdminPart = {
      ...roles,
      permission: 'x',
      isAllowed: () => Promise.resolve(false),
    };

    renderAt('/admin', [], [unitUsers, refused]);

    expect(await screen.findByTestId('admin-users')).toBeInTheDocument();
    expect(screen.queryByTestId('admin-roles')).not.toBeInTheDocument();
    expect(screen.getByTestId('navigation')).toHaveTextContent('/admin');
  });
});
