import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('Halls', () => {
  it('lists the halls with their capacity', async () => {
    await renderAt('/backoffice/halls');
    expect(await screen.findByRole('rowheader', { name: 'Main Hall' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: '60' })).toBeInTheDocument();
  });

  it('creates a hall from rows and seats per row, sending an idempotency key', async () => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.type(await screen.findByLabelText(/Hall name/), 'Studio');
    await userEvent.type(screen.getByLabelText(/Zone name/), 'Floor');
    await userEvent.type(screen.getByLabelText(/Number of rows/), '2');
    await userEvent.type(screen.getByLabelText(/Seats per row/), '3');
    await userEvent.click(screen.getByRole('button', { name: 'Create hall' }));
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

  it('shows what is missing inline, without browser balloons, and sends nothing', async () => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.click(await screen.findByRole('button', { name: 'Create hall' }));
    const name = await screen.findByLabelText(/Hall name/);
    await waitFor(() => {
      expect(name).toHaveAttribute('aria-invalid', 'true');
    });
    expect(name).toHaveAccessibleDescription(/Enter a name for the hall./);
    expect(host.calls.some((c) => c.method === 'POST')).toBe(false);
  });
});
