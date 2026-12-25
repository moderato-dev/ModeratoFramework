import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { applications, backendWithTwoPages, connections, key, renderAt } from '../../test/app.js';

const keys = [key, { ...key, personalKeyId: 'k2' }];

describe('Ending the last item of page 2', () => {
  it.each([
    [
      'the own connections',
      '/my-account',
      '/account/connections',
      connections,
      'connections',
      'end-c1',
      'end-c2',
    ],
    [
      'the own keys',
      '/my-account',
      '/account/personal-keys',
      keys,
      'keys',
      'revoke-k1',
      'revoke-k2',
    ],
    [
      'the keys of a tenant',
      '/applications',
      '/personal-keys',
      keys,
      'keys',
      'revoke-k1',
      'revoke-k2',
    ],
    [
      'the applications',
      '/applications',
      '/applications',
      applications,
      'applications',
      `end-all-${connections[0]?.clientId ?? ''}`,
      'end-all-mcp-1234',
    ],
  ])('shows page 1 of %s again', async (_, route, path, items, list, first, last) => {
    render((await renderAt(route, { fetch: backendWithTwoPages(path, items) })).element);
    await userEvent.click(await screen.findByTestId(`${list}-pagination-next`));

    await userEvent.click(await screen.findByTestId(last));
    const confirm = screen.queryByTestId('confirm');
    if (confirm) {
      await userEvent.click(confirm);
    }

    await waitFor(() => {
      expect(screen.queryByTestId(last)).not.toBeInTheDocument();
    });
    expect(await screen.findByTestId(first)).toBeInTheDocument();
  });
});
