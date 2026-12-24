import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { performanceId, renderAt } from '../../../test/app.js';

async function typeMoment(testId: string, digits: string) {
  const [first] = within(await screen.findByTestId(testId)).getAllByRole('spinbutton');
  await userEvent.click(first!);
  await userEvent.keyboard(digits); // month, day, year, hour, minute, AM or PM: each segment moves on by itself
}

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

  it('asks for the hall before it schedules a performance', async () => {
    const { host } = await renderAt('/backoffice/performances');
    await userEvent.type(await screen.findByTestId('performance-title'), 'Autumn Concert');
    await typeMoment('performance-start', '012020270800P');
    await typeMoment('performance-end', '012020271030P');
    await userEvent.click(screen.getByTestId('schedule-performance'));
    await waitFor(() => {
      expect(screen.getByTestId('performance-hall')).toHaveAccessibleDescription('Choose a hall.');
    });
    expect(
      host.calls.some((c) => c.method === 'POST' && c.path === '/api/catalog/performances'),
    ).toBe(false);
  });

  async function fillIn(start: string, end: string) {
    const hall = await screen.findByTestId('performance-hall');
    await waitFor(() => {
      expect(within(hall).getAllByRole('option').length).toBeGreaterThan(1);
    });
    await userEvent.selectOptions(hall, within(hall).getAllByRole('option').at(-1)!);
    await userEvent.type(screen.getByTestId('performance-title'), 'Autumn Concert');
    await typeMoment('performance-start', start);
    await typeMoment('performance-end', end);
    await userEvent.click(screen.getByTestId('schedule-performance'));
  }

  it('sends the start and end as moments', async () => {
    const { host } = await renderAt('/backoffice/performances');
    await fillIn('012020270800P', '012020271030P');
    await waitFor(() => {
      expect(
        host.calls.find((c) => c.method === 'POST' && c.path === '/api/catalog/performances')?.body,
      ).toMatchObject({
        startsAt: new Date('2027-01-20T20:00').toISOString(),
        endsAt: new Date('2027-01-20T22:30').toISOString(),
      });
    });
  });

  it('refuses an end before the start at the field', async () => {
    await renderAt('/backoffice/performances');
    await fillIn('012020270800P', '012020270700P');
    await waitFor(() => {
      expect(screen.getByTestId('performance-end')).toHaveTextContent(
        'The end must be after the start.',
      );
    });
  });
});
