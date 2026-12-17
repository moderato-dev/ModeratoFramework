import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { bookingFeature, bookingMessages } from '../src/index.js';
import { createBackend, orderId, orderOf, performanceId, seatMapOf, type FakeState } from './backend.js';

function newState(overrides: Partial<FakeState> = {}): FakeState {
  return { seatMap: seatMapOf({ A3: 'Held', A4: 'Sold' }), order: orderOf(), payment: undefined, orders: [], ...overrides };
}

async function renderAt(path: string, state: FakeState, language = 'en') {
  const backend = createBackend(state);
  const i18n = await createI18n({ language, namespaces: [bookingMessages] });
  const app = testApp({
    features: [bookingFeature],
    components: tailwindComponents,
    fetch: backend.fetch,
    path,
    i18n,
    user: { id: 'buyer-1', name: 'Bob', email: 'bob@globex.example', permissions: ['reservations.orders.place', 'catalog.read'] },
  });
  render(app.element);
  return { ...app, backend };
}

const seatBox = (label: string) => screen.findByRole('checkbox', { name: new RegExp(`^${label}\\b`) });

describe('Choosing seats', () => {
  const path = `/booking/performances/${performanceId}`;

  it('shows the seats of each zone, with held and sold seats not selectable', async () => {
    await renderAt(path, newState());
    expect(await screen.findByRole('heading', { level: 1, name: 'Spring Gala' })).toBeInTheDocument();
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

  it('allows at most 8 seats', async () => {
    await renderAt(path, newState({ seatMap: seatMapOf({}, 10) }));
    for (let i = 1; i <= 8; i++) await userEvent.click(await seatBox(`A${String(i)}`));
    expect(await screen.findByText('You can hold at most 8 seats.')).toBeInTheDocument();
    expect(await seatBox('A9')).toBeDisabled();
  });

  it('holds the chosen seats and opens the order, sending an idempotency key', async () => {
    const { backend, router } = await renderAt(path, newState());
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(screen.getByRole('button', { name: 'Hold seats' }));
    await waitFor(() => { expect(router.state.location.pathname).toBe(`/booking/orders/${orderId}`); });
    const post = backend.recorded.find((r) => r.method === 'POST' && r.path === '/api/reservations/orders');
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
        return Response.json({ status: 409, title: 'Conflict', detail: 'Seat A1 is no longer available.', code: 'seats.unavailable' }, { status: 409, headers: { 'Content-Type': 'application/problem+json' } });
      }
      return undefined;
    };
    await renderAt(path, state);
    await userEvent.click(await seatBox('A1'));
    await userEvent.click(await seatBox('A2'));
    await userEvent.click(screen.getByRole('button', { name: 'Hold seats' }));
    const alert = await screen.findByRole('alert');
    expect(within(alert).getByText(/taken by someone else/)).toBeInTheDocument();
    expect(within(alert).getByText(/Seat A1 is no longer available\./)).toBeInTheDocument();
    await waitFor(() => { expect(screen.getByRole('checkbox', { name: 'A1 (held)' })).toBeDisabled(); });
    expect(screen.getByRole('checkbox', { name: 'A2' })).toBeChecked();
    expect(screen.queryByTestId('ticket-type-A1')).not.toBeInTheDocument();
  });
});

describe('An order', () => {
  const path = `/booking/orders/${orderId}`;

  it('breaks the price down: seats, demand price level, discount and total', async () => {
    const discount = { kind: 'Code', code: 'WELCOME10', percentage: 10, amountInCents: 900 };
    await renderAt(path, newState({ order: orderOf({ discount, totalInCents: 8100 }) }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Your order' })).toBeInTheDocument();
    expect(await screen.findByText('High')).toBeInTheDocument();
    expect(screen.getByText('Subtotal')).toBeInTheDocument();
    expect(screen.getByText('−€9.00')).toBeInTheDocument();
    expect(screen.getByText('€81.00')).toBeInTheDocument();
    expect(screen.getByText('Discount (WELCOME10)')).toBeInTheDocument();
  });

  it('applies a discount code', async () => {
    const state = newState();
    const { backend } = await renderAt(path, state);
    await userEvent.type(await screen.findByLabelText(/Discount code/), 'WELCOME10');
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }));
    await waitFor(() => { expect(backend.recorded.some((r) => r.path === `/api/reservations/orders/${orderId}/discount-code`)).toBe(true); });
  });

  it('shows a refused discount code inline at the field', async () => {
    const state = newState();
    state.intercept = (request) =>
      request.method === 'POST' && request.url.endsWith('/discount-code')
        ? Response.json({ status: 422, title: 'Unprocessable', detail: 'This code has expired.' }, { status: 422, headers: { 'Content-Type': 'application/problem+json' } })
        : undefined;
    await renderAt(path, state);
    await userEvent.type(await screen.findByLabelText(/Discount code/), 'OLD10');
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }));
    const field = await screen.findByLabelText(/Discount code/);
    await waitFor(() => { expect(field).toHaveAttribute('aria-invalid', 'true'); });
    expect(field).toHaveAccessibleDescription(/This code has expired./);
  });

  it('validates the buyer details inline before checkout, without browser balloons', async () => {
    const { backend } = await renderAt(path, newState());
    const submit = await screen.findByRole('button', { name: 'Continue to payment' });
    await userEvent.clear(screen.getByLabelText(/Name/));
    await userEvent.clear(screen.getByLabelText(/Email/));
    await userEvent.click(submit);
    expect((await screen.findAllByText('Enter your name.')).length).toBeGreaterThan(0);
    expect(screen.getByLabelText(/Name/)).toHaveAttribute('aria-invalid', 'true');
    expect(backend.recorded.some((r) => r.path.endsWith('/checkout'))).toBe(false);
  });

  it('checks out with the buyer details, then offers the payment provider once the payment exists', async () => {
    const state = newState();
    const { backend } = await renderAt(path, state);
    await userEvent.click(await screen.findByRole('button', { name: 'Continue to payment' }));
    await waitFor(() => { expect(backend.recorded.find((r) => r.path.endsWith('/checkout'))?.body).toEqual({ buyerEmail: 'bob@globex.example', buyerName: 'Bob' }); });
    expect(await screen.findByText('Preparing your payment…')).toBeInTheDocument();
    state.payment = { paymentId: 'p1', orderId, state: 'Pending', amountInCents: 9000, currency: 'EUR', redirectUrl: 'http://psp.test/sessions/s1', isRefundRequested: false, startedAt: new Date().toISOString(), version: 1 };
    expect(await screen.findByRole('link', { name: 'Pay at the payment provider' }, { timeout: 5000 })).toHaveAttribute('href', 'http://psp.test/sessions/s1');
  });

  it.each([
    ['Paid', 'Payment received'],
    ['Cancelled', 'Order cancelled'],
    ['Expired', 'Your hold expired'],
  ])('tells the buyer when the order is %s', async (orderState, title) => {
    await renderAt(path, newState({ order: orderOf({ state: orderState }) }));
    expect(await screen.findByText(title)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Continue to payment' })).not.toBeInTheDocument();
  });

  it('cancels a held order after confirmation', async () => {
    const { backend } = await renderAt(path, newState());
    await userEvent.click(await screen.findByRole('button', { name: 'Cancel order' }));
    await userEvent.click(await screen.findByRole('button', { name: 'Yes, cancel' }));
    await waitFor(() => { expect(backend.recorded.some((r) => r.path.endsWith('/cancel'))).toBe(true); });
  });
});

describe('My orders', () => {
  it('lists only my orders, asking the API for my customer id', async () => {
    const orders = [{ orderId, performanceId, customerId: 'buyer-1', state: 'Paid', tickets: 2, totalInCents: 9000, placedAt: new Date().toISOString(), expiresAt: new Date().toISOString() }];
    const { backend } = await renderAt('/booking/orders', newState({ orders }));
    expect(await screen.findByRole('link', { name: /€90.00/ })).toHaveAttribute('href', `/booking/orders/${orderId}`);
    expect(backend.recorded.find((r) => r.method === 'QUERY')?.body).toMatchObject({ customerId: 'buyer-1' });
  });

  it('says so when there are no orders', async () => {
    await renderAt('/booking/orders', newState());
    expect(await screen.findByText('You have no orders yet')).toBeInTheDocument();
  });
});
