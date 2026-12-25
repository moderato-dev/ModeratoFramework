import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { backend, renderAt, settings } from '../../../test/app.js';

const codex = 'https://codex.example/client.json';

describe('Which AI products may connect', () => {
  it('saves an added product; what follows the level above keeps following it', async () => {
    const { fetch, changes } = backend();
    render((await renderAt('/settings/ai-products', { fetch })).element);

    await userEvent.type(await screen.findByTestId('mcp-clients-verified'), `{enter}${codex}`);
    await userEvent.click(screen.getByTestId('mcp-clients-save'));

    await waitFor(() => {
      expect(changes()).toMatchObject([
        {
          method: 'PUT',
          path: '/settings/mcp-clients',
          body: {
            policy: null,
            verifiedClients: [...settings.verifiedClients, codex],
            namedClients: null,
          },
        },
      ]);
    });
  });

  it('refuses a line that is no client ID', async () => {
    const { fetch, changes } = backend();
    render((await renderAt('/settings/ai-products', { fetch })).element);

    await userEvent.type(await screen.findByTestId('mcp-clients-named'), 'two words');
    await userEvent.click(screen.getByTestId('mcp-clients-save'));

    expect(await screen.findByTestId('mcp-clients-named')).toBeInvalid();
    expect(changes()).toEqual([]);
  });

  it('goes back to the default', async () => {
    const { fetch, changes } = backend();
    render((await renderAt('/settings/ai-products', { fetch })).element);

    await userEvent.click(await screen.findByTestId('mcp-clients-default'));

    await waitFor(() => {
      expect(changes()).toMatchObject([
        { body: { policy: null, verifiedClients: null, namedClients: null } },
      ]);
    });
  });
});
