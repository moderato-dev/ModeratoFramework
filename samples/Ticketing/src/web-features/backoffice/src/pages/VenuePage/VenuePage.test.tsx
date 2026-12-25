import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeHost, renderAt } from '../../../test/app.js';

const venue = {
  unitType: 'venue',
  id: '0197a3a0-0000-7000-8000-0000000000e1',
  slug: 'city-theatre',
  name: 'City Theatre',
  isArchived: false,
  hasList: true,
};

function hostWith(levels: unknown[], canManage = true) {
  const host = fakeHost();
  const renamed: unknown[] = [];
  return {
    renamed,
    host: {
      ...host,
      fetch: async (request: Request): Promise<Response> => {
        const { pathname } = new URL(request.url);
        if (pathname === '/api/moderato/units/current') {
          return Response.json({ levels });
        }
        if (pathname === '/api/catalog/venues/access') {
          return Response.json({ canManage });
        }
        if (pathname === '/api/moderato/units/options') {
          return Response.json({ items: [venue], hasMore: false });
        }
        if (request.method === 'PUT' && pathname === `/api/catalog/venues/${venue.id}`) {
          renamed.push(await request.json());
          return new Response(null, { status: 204 });
        }
        return host.fetch(request);
      },
    },
  };
}

describe('The settings of a venue', () => {
  it('show its name and save a new one under the same address', async () => {
    const { host, renamed } = hostWith([venue]);
    await renderAt('/venue', host, ['catalog.venues.manage']);
    const name = await screen.findByTestId('venue-name');
    expect(name).toHaveValue('City Theatre');

    await userEvent.clear(name);
    await userEvent.type(name, 'Grand Theatre');
    await userEvent.click(screen.getByTestId('venue-save'));

    await waitFor(() => {
      expect(renamed).toEqual([{ slug: 'city-theatre', name: 'Grand Theatre' }]);
    });
    await waitFor(() => {
      expect(screen.getByTestId('venue-save')).toBeDisabled();
    });
  });

  it('do not save an empty name', async () => {
    const { host, renamed } = hostWith([venue]);
    await renderAt('/venue', host, ['catalog.venues.manage']);
    await userEvent.clear(await screen.findByTestId('venue-name'));

    await userEvent.tab();

    expect(await screen.findByTestId('venue-name')).toBeInvalid();
    await userEvent.click(screen.getByTestId('venue-save'));
    expect(renamed).toEqual([]);
  });

  it('are refused to who does not manage this venue', async () => {
    const { host } = hostWith([venue], false);
    await renderAt('/venue', host, []);

    expect(await screen.findByTestId('venue-refused')).toHaveTextContent(
      'You do not have access to this.',
    );
    expect(screen.queryByTestId('venue-name')).not.toBeInTheDocument();
  });

  it('list the venues to open when the address names none', async () => {
    const { host } = hostWith([]);
    await renderAt('/venue', host, ['catalog.venues.manage']);

    expect(await screen.findByTestId('venue-none')).toHaveTextContent('Open a venue first');
    expect(await screen.findByTestId('venue-open-city-theatre')).toHaveAttribute(
      'href',
      '/v/city-theatre/venue',
    );
  });
});
