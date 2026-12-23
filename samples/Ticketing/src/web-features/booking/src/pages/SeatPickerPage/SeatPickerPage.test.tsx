import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { orderId, performanceId, seatMapOf } from '../../../test/backend.js';
import { newState, renderAt, seatBox } from '../../../test/app.js';

describe('Choosing seats', () => {
  const path = `/booking/performances/${performanceId}`;

  it('shows the seats of each zone, with held and sold seats not selectable', async () => {
    await renderAt(path, newState());
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Spring Gala' }),
    ).toBeInTheDocument();
    expect(await screen.findByRole('heading', { level: 2, name: 'Stalls' })).toBeInTheDocument();
    expect(await seatBox('A1')).toBeEnabled();
    expect(await screen.findByRole('checkbox', { name: 'A3 (held)' })).toBeDisabled();
    expect(await screen.findByRole('checkbox', { name: 'A4 (sold)' })).toBeDisabled();
  });

  it('shows the demand price level', async () => {
    await renderAt(path, newState());
    expect(await screen.findByText('Demand price level: High')).toBeInTheDocument();
  });

  it('lists the chosen seats with a ticket type and the total', async () => {
    await renderAt(path, newState());
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(await seatBox('A2'));
    expect(await screen.findByTestId('ticket-type-A2')).toBeInTheDocument();
    expect(await screen.findByText('Total: €120.00')).toBeInTheDocument();
  });

  it('allows as many seats as the seat map says', async () => {
    await renderAt(path, newState({ seatMap: { ...seatMapOf(), maxSeatsPerOrder: 2 } }));
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(await seatBox('A2'));
    expect(await screen.findByText('You can hold at most 2 seats.')).toBeInTheDocument();
    expect(await seatBox('A3')).toBeDisabled();
  });

  it('holds the chosen seats and opens the order, sending an idempotency key', async () => {
    const { backend, router } = await renderAt(path, newState());
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(screen.getByRole('button', { name: 'Hold seats' }));
    await waitFor(() => {
      expect(router.state.location.pathname).toBe(`/booking/orders/${orderId}`);
    });
    const post = backend.recorded.find(
      (r) => r.method === 'POST' && r.path === '/api/reservations/orders',
    );
    expect(post?.body).toEqual({ performanceId, seats: [{ seat: 'A1', ticketType: 'Adult' }] });
    expect(post?.headers.get('Idempotency-Key')).toBeTruthy();
  });

  it('keeps Hold seats disabled until a seat is chosen', async () => {
    await renderAt(path, newState());
    await seatBox('A1');
    expect(screen.getByRole('button', { name: 'Hold seats' })).toBeDisabled();
  });

  it('explains inline when a seat was taken meanwhile, refreshes the map and drops the seat from the selection', async () => {
    const state = newState();
    state.intercept = (request) => {
      if (request.method === 'POST') {
        state.seatMap = seatMapOf({ A1: 'Held' });
        return Response.json(
          {
            status: 409,
            title: 'Conflict',
            detail: 'Seat A1 is no longer available.',
            code: 'seats.unavailable',
          },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        );
      }
      return undefined;
    };
    await renderAt(path, state);
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(await seatBox('A2'));
    await userEvent.click(screen.getByRole('button', { name: 'Hold seats' }));
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveAttribute('data-testid', 'seats-taken');
    expect(alert).toHaveTextContent('Seat A1 is no longer available.');
    await waitFor(() => {
      expect(screen.getByRole('checkbox', { name: 'A1 (held)' })).toBeDisabled();
    });
    expect(screen.getByRole('checkbox', { name: 'A2' })).toBeChecked();
    expect(screen.queryByTestId('ticket-type-A1')).not.toBeInTheDocument();
  });
});
