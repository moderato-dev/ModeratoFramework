import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { hallId, renderAt } from '../../../test/app.js';

describe('Halls', () => {
  it('lists the halls with their capacity', async () => {
    await renderAt('/backoffice/halls');
    expect(await screen.findByRole('rowheader', { name: 'Main Hall' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: '60' })).toBeInTheDocument();
  });

  it('asks the host to search and sort, and keeps both in the URL', async () => {
    const { host, router } = await renderAt('/backoffice/halls');
    await userEvent.type(await screen.findByTestId('halls-search'), 'main');
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ q: 'main' });
    });
    const [, capacity] = within(screen.getByTestId('halls')).getAllByRole('columnheader');
    await userEvent.click(capacity as HTMLElement);
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ q: 'main', sort: 'Capacity' });
    });
    await waitFor(() => {
      expect(host.calls.at(-1)?.search).toMatchObject({
        Search: 'main',
        Sort: 'Capacity',
        Direction: 'Ascending',
      });
    });
    await userEvent.click(screen.getByTestId('halls-clear-filters'));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ sort: 'Capacity' });
    });
  });

  it('shows the seating of a hall beside the list, and closes it again', async () => {
    const { router } = await renderAt('/backoffice/halls?q=main');
    await userEvent.click(await screen.findByRole('rowheader', { name: 'Main Hall' }));
    await waitFor(() => {
      expect(screen.getByTestId('hall-panel')).toHaveAccessibleName('Main Hall');
    });
    expect(router.state.location.search).toEqual({ q: 'main', hall: hallId });
    await userEvent.click(screen.getByTestId('hall-seating-Stalls-toggle'));
    expect(screen.getByTestId('hall-seating-Stalls/A')).toBeInTheDocument();
    expect(screen.getByTestId('halls')).toBeInTheDocument();
    await userEvent.click(screen.getByTestId('hall-panel-close'));
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ q: 'main' });
    });
    expect(screen.queryByTestId('hall-panel')).not.toBeInTheDocument();
  });

  it('opens the seating from a link', async () => {
    await renderAt(`/backoffice/halls?hall=${hallId}`);
    expect(await screen.findByTestId('hall-seating-Balcony')).toBeInTheDocument();
  });

  it('creates a hall from rows and seats per row, sending an idempotency key', async () => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.type(await screen.findByTestId('hall-name'), 'Studio');
    await userEvent.type(screen.getByTestId('hall-zone'), 'Floor');
    await userEvent.type(screen.getByTestId('hall-rows'), '2');
    await userEvent.type(screen.getByTestId('hall-seats'), '3');
    await userEvent.click(screen.getByTestId('create-hall'));
    await waitFor(() => {
      expect(host.calls.some((c) => c.method === 'POST' && c.path === '/api/catalog/halls')).toBe(
        true,
      );
    });
    const post = host.calls.find((c) => c.method === 'POST' && c.path === '/api/catalog/halls');
    expect(post?.body).toEqual({
      name: 'Studio',
      zones: [
        {
          name: 'Floor',
          rows: [
            { label: 'A', seats: ['A1', 'A2', 'A3'] },
            { label: 'B', seats: ['B1', 'B2', 'B3'] },
          ],
        },
      ],
    });
    expect(post?.headers.get('Idempotency-Key')).toBeTruthy();
  });

  it('creates the hall on Enter in the last field', async () => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.type(await screen.findByTestId('hall-name'), 'Studio');
    await userEvent.type(screen.getByTestId('hall-zone'), 'Floor');
    await userEvent.type(screen.getByTestId('hall-rows'), '4');
    await userEvent.type(screen.getByTestId('hall-seats'), '8{Enter}');
    await waitFor(() => {
      expect(host.calls.some((c) => c.method === 'POST' && c.path === '/api/catalog/halls')).toBe(
        true,
      );
    });
  });

  it.each([
    ['Enter', '9999{Enter}'],
    ['a click on the button', '9999'],
  ])('refuses more seats per row than allowed on %s', async (how, seats) => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.type(await screen.findByTestId('hall-name'), 'Studio');
    await userEvent.type(screen.getByTestId('hall-zone'), 'Floor');
    await userEvent.type(screen.getByTestId('hall-rows'), '1');
    await userEvent.type(screen.getByTestId('hall-seats'), seats);
    if (how !== 'Enter') {
      await userEvent.click(screen.getByTestId('create-hall'));
    }

    await waitFor(() => {
      expect(screen.getByTestId('hall-seats')).toHaveAccessibleDescription(
        'Enter how many seats per row (1 to 50).',
      );
    });
    expect(screen.getByTestId('hall-seats')).toHaveValue('9,999');
    expect(host.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('reports a number of rows below the minimum on leaving the field', async () => {
    await renderAt('/backoffice/halls');
    await userEvent.type(await screen.findByTestId('hall-rows'), '0');
    await userEvent.tab();

    await waitFor(() => {
      expect(screen.getByTestId('hall-rows')).toHaveAccessibleDescription(
        'Enter how many rows (1 to 26).',
      );
    });
    expect(screen.getByTestId('hall-rows')).toHaveValue('0');
  });

  it('shows what is missing inline, without browser balloons, and sends nothing', async () => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.click(await screen.findByTestId('create-hall'));
    const name = await screen.findByTestId('hall-name');
    await waitFor(() => {
      expect(name).toHaveAttribute('aria-invalid', 'true');
    });
    expect(name).toHaveAccessibleDescription(/Enter a name for the hall./);
    expect(host.calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('lists every wrong field after one submit of an untouched form', async () => {
    await renderAt('/backoffice/halls');
    await userEvent.click(await screen.findByTestId('create-hall'));
    const summary = await screen.findByRole('alert');
    expect(within(summary).getAllByRole('link')).toHaveLength(4);
  });
});
