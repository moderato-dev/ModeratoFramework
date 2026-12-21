import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { performanceId, renderAt } from '../../../test/app.js';

describe('Performances', () => {
  it('lists the performances with their state', async () => {
    await renderAt('/backoffice/performances');
    expect(await screen.findByRole('link', { name: 'Spring Gala' })).toHaveAttribute(
      'href',
      `/backoffice/performances/${performanceId}`,
    );
    expect(screen.getByRole('gridcell', { name: 'Draft' })).toBeInTheDocument();
  });

  it('asks for the hall and the date before it schedules a performance', async () => {
    const { host } = await renderAt('/backoffice/performances');
    await userEvent.type(await screen.findByLabelText(/Title/), 'Autumn Concert');
    await userEvent.type(screen.getByLabelText(/Start time/), '20:00');
    await userEvent.type(screen.getByLabelText(/End time/), '22:30');
    await userEvent.click(screen.getByRole('button', { name: 'Schedule performance' }));
    expect((await screen.findAllByText('Choose a hall.')).length).toBeGreaterThan(0);
    expect(
      host.calls.some((c) => c.method === 'POST' && c.path === '/api/catalog/performances'),
    ).toBe(false);
  });
});
