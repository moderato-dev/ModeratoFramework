import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { performanceId, renderAt } from '../../../test/app.js';

describe('Performances', () => {
  it('lists the performances with their state', async () => {
    await renderAt('/backoffice/performances');
    const title = await screen.findByRole('rowheader', { name: 'Spring Gala' });
    expect(within(title).getByRole('link')).toHaveAttribute(
      'href',
      `/backoffice/performances/${performanceId}`,
    );
    expect(screen.getByTestId('performance-status-Draft')).toBeInTheDocument();
  });

  it('filters on the state through the URL, and the host does the filtering', async () => {
    const { host, router } = await renderAt('/backoffice/performances');
    await userEvent.selectOptions(await screen.findByTestId('performances-state'), 'OnSale');
    await waitFor(() => {
      expect(router.state.location.search).toEqual({ state: 'OnSale' });
    });
    await waitFor(() => {
      expect(
        host.calls.findLast((c) => c.method === 'QUERY' && c.path.endsWith('/performances'))?.body,
      ).toMatchObject({ state: 'OnSale', page: 1 });
    });
  });

  it('asks for the hall and the date before it schedules a performance', async () => {
    const { host } = await renderAt('/backoffice/performances');
    await userEvent.type(await screen.findByTestId('performance-title'), 'Autumn Concert');
    await userEvent.type(screen.getByTestId('performance-start'), '20:00');
    await userEvent.type(screen.getByTestId('performance-end'), '22:30');
    await userEvent.click(screen.getByTestId('schedule-performance'));
    await waitFor(() => {
      expect(screen.getByTestId('performance-hall')).toHaveAccessibleDescription('Choose a hall.');
    });
    expect(
      host.calls.some((c) => c.method === 'POST' && c.path === '/api/catalog/performances'),
    ).toBe(false);
  });
});
