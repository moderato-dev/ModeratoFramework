import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { acme, ada, backend, globex, renderAt } from '../../../test/app.js';

describe('One tenant', () => {
  it('blocks a user and lets them in again', async () => {
    const { fetch, sent } = backend();
    render((await renderAt(`/tenants/${acme.tenantId}`, { fetch })).element);

    await userEvent.click(await screen.findByTestId(`block-${ada.appUserId}`));
    await userEvent.click(await screen.findByTestId(`unblock-${ada.appUserId}`));

    expect(await screen.findByTestId(`block-${ada.appUserId}`)).toHaveAccessibleName(
      'Block Ada Lovelace',
    );
    expect(sent.map(({ url }) => url).filter((url) => url.startsWith('POST'))).toEqual([
      `POST /api/moderato/tenants/${acme.tenantId}/users/${ada.appUserId}/disable`,
      `POST /api/moderato/tenants/${acme.tenantId}/users/${ada.appUserId}/enable`,
    ]);
  });

  it('takes the filters and sort of its address to the server', async () => {
    const { fetch, sent } = backend();
    const address = `/tenants/${acme.tenantId}?q=ada&status=blocked&sort=LastSignIn&direction=descending`;
    render((await renderAt(address, { fetch })).element);

    await screen.findByTestId(`block-${ada.appUserId}`);
    expect(sent.find(({ url }) => url.endsWith('/users'))?.body).toEqual({
      search: 'ada',
      isEnabled: false,
      sort: 'LastSignIn',
      direction: 'Descending',
      page: 1,
      pageSize: 25,
    });
  });

  it('says why a user cannot be blocked', async () => {
    const { fetch } = backend({
      refusal: {
        status: 422,
        title: 'Unprocessable',
        detail: 'This is the last tenant admin.',
        code: 'identity.last-tenant-admin',
      },
    });
    render((await renderAt(`/tenants/${acme.tenantId}`, { fetch })).element);

    await userEvent.click(await screen.findByTestId(`block-${ada.appUserId}`));

    expect(await screen.findByTestId('user-problem')).toHaveTextContent('last tenant admin');
  });

  it('says that the tenant is suspended', async () => {
    render((await renderAt(`/tenants/${globex.tenantId}`)).element);

    expect(await screen.findByTestId('tenant-suspended')).toHaveTextContent('Nobody can sign in');
  });

  it('shows no users without the permission', async () => {
    render(
      (await renderAt(`/tenants/${acme.tenantId}`, { user: { permissions: ['tenants.read'] } }))
        .element,
    );

    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent('Acme Events');
    expect(screen.queryByTestId('users')).not.toBeInTheDocument();
  });
});
