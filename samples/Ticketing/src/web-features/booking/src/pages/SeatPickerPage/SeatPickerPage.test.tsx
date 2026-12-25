import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { orderId, performanceId, seatMapOf } from '../../../test/backend.js';
import { newState, renderAt, seatBox } from '../../../test/app.js';

describe('Choosing seats', () => {
  const path = `/booking/performances/${performanceId}`;

  it('shows the seats of each zone, with held and sold seats not selectable', async () => {
    await renderAt(path, newState());
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent('Spring Gala');
    expect(await screen.findByRole('heading', { level: 2 })).toHaveTextContent('Stalls');
    expect(await seatBox('A1')).toBeEnabled();
    expect(await seatBox('A3')).toBeDisabled();
    expect(await seatBox('A3')).toHaveAccessibleName('A3 (held)');
    expect(await seatBox('A4')).toBeDisabled();
    expect(await seatBox('A4')).toHaveAccessibleName('A4 (sold)');
  });

  it('shows the demand price level', async () => {
    await renderAt(path, newState());
    expect(await screen.findByTestId('price-level')).toHaveTextContent('Demand price level: High');
  });

  it('lists the chosen seats with a ticket type and the total', async () => {
    await renderAt(path, newState());
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(await seatBox('A2'));
    expect(await screen.findByTestId('ticket-type-A2')).toBeInTheDocument();
    expect(await screen.findByTestId('total')).toHaveTextContent('Total: €120.00');
  });

  it('allows as many seats as the seat map says', async () => {
    await renderAt(path, newState({ seatMap: { ...seatMapOf(), maxSeatsPerOrder: 2 } }));
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(await seatBox('A2'));
    expect(await screen.findByTestId('max-seats')).toHaveTextContent(
      'You can hold at most 2 seats.',
    );
    expect(await seatBox('A3')).toBeDisabled();
  });

  it('holds the chosen seats and opens the order, sending an idempotency key', async () => {
    const { backend, router } = await renderAt(path, newState());
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(screen.getByTestId('hold-seats'));
    await waitFor(() => {
      expect(router.state.location.pathname).toBe(`/booking/orders/${orderId}`);
    });
    const post = backend.recorded.find(
      (r) => r.method === 'POST' && r.path === '/api/reservations/orders',
    );
    expect(post?.body).toEqual({ performanceId, seats: [{ seat: 'A1', ticketType: 'Adult' }] });
    expect(post?.headers.get('Idempotency-Key')).toBeTruthy();
  });

  it('sends the same attempt when Hold seats is pressed again after a lost answer', async () => {
    const state = newState();
    let isLost = false;
    state.intercept = (request) => {
      if (request.method === 'POST' && !isLost) {
        isLost = true;
        throw new TypeError('Failed to fetch');
      }
      return undefined;
    };
    const { backend, router } = await renderAt(path, state);
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(screen.getByTestId('hold-seats'));
    expect(await screen.findByTestId('hold-failed')).toBeInTheDocument();
    await userEvent.click(screen.getByTestId('hold-seats'));
    await waitFor(() => {
      expect(router.state.location.pathname).toBe(`/booking/orders/${orderId}`);
    });
    const [first, second] = backend.recorded.filter((r) => r.method === 'POST');
    expect(first?.headers.get('Idempotency-Key')).toBeTruthy();
    expect(second?.headers.get('Idempotency-Key')).toBe(first?.headers.get('Idempotency-Key'));
  });

  it('keeps Hold seats disabled until a seat is chosen', async () => {
    await renderAt(path, newState());
    await seatBox('A1');
    expect(screen.getByTestId('hold-seats')).toBeDisabled();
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
    await userEvent.click(screen.getByTestId('hold-seats'));
    const alert = await screen.findByRole('alert');
    expect(alert).toHaveAttribute('data-testid', 'seats-taken');
    expect(alert).toHaveTextContent('Seat A1 is no longer available.');
    await waitFor(() => {
      expect(screen.getByTestId('seat-A1')).toBeDisabled();
    });
    expect(screen.getByTestId('seat-A2')).toHaveAttribute('aria-pressed', 'true');
    expect(screen.queryByTestId('ticket-type-A1')).not.toBeInTheDocument();
  });
});
