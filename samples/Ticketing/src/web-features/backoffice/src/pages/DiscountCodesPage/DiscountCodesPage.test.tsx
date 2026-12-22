import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { fakeHost, renderAt } from '../../../test/app.js';

describe('Discount codes', () => {
  it('lists codes with their redemptions and deactivates one', async () => {
    const { host } = await renderAt('/backoffice/discount-codes');
    expect(await screen.findByRole('rowheader', { name: 'WELCOME10' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: '3 / 100' })).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Deactivate WELCOME10' }));
    await waitFor(() => {
      expect(
        host.calls.some((c) => c.path === '/api/reservations/discount-codes/dc1/deactivate'),
      ).toBe(true);
    });
  });

  it('shows why deactivating a code failed', async () => {
    const host = fakeHost();
    const refusing: typeof host = {
      ...host,
      fetch: (request) =>
        request.url.endsWith('/deactivate')
          ? Promise.resolve(
              Response.json(
                { status: 422, title: 'Unprocessable', detail: 'The code is already inactive.' },
                { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
              ),
            )
          : host.fetch(request),
    };
    await renderAt('/backoffice/discount-codes', refusing);

    await userEvent.click(await screen.findByRole('button', { name: 'Deactivate WELCOME10' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('The code is already inactive.');
  });

  it('refuses a code with unusual characters inline', async () => {
    await renderAt('/backoffice/discount-codes');
    await userEvent.type(await screen.findByLabelText(/^Code/), 'no spaces!');
    await userEvent.click(screen.getByRole('button', { name: 'Create code' }));
    const code = await screen.findByLabelText(/^Code/);
    await waitFor(() => {
      expect(code).toHaveAttribute('aria-invalid', 'true');
    });
  });
});
