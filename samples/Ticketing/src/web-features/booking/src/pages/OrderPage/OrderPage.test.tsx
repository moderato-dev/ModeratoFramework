import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { orderId, orderOf } from '../../../test/backend.js';
import { newState, renderAt } from '../../../test/app.js';

describe('An order', () => {
  const path = `/booking/orders/${orderId}`;

  it('breaks the price down: seats, demand price level, discount and total', async () => {
    const discount = { kind: 'Code', code: 'WELCOME10', percentage: 10, amountInCents: 900 };
    await renderAt(path, newState({ order: orderOf({ discount, totalInCents: 8100 }) }));
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Your order' }),
    ).toBeInTheDocument();
    expect(await screen.findByText('High')).toBeInTheDocument();
    const prices = screen.getByTestId('order-prices');
    expect(prices).toHaveTextContent('Subtotal');
    expect(prices).toHaveTextContent('Discount (WELCOME10)−€9.00');
    expect(prices).toHaveTextContent('€81.00');
  });

  it('applies a discount code', async () => {
    const state = newState();
    const { backend } = await renderAt(path, state);
    await userEvent.type(await screen.findByLabelText(/Discount code/), 'WELCOME10');
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }));
    await waitFor(() => {
      expect(
        backend.recorded.some(
          (r) => r.path === `/api/reservations/orders/${orderId}/discount-code`,
        ),
      ).toBe(true);
    });
  });

  it('shows a refused discount code as one message above the form, not at the field', async () => {
    const state = newState();
    state.intercept = (request) =>
      request.method === 'POST' && request.url.endsWith('/discount-code')
        ? Response.json(
            { status: 422, title: 'Unprocessable', detail: 'This code has expired.' },
            { status: 422, headers: { 'Content-Type': 'application/problem+json' } },
          )
        : undefined;
    await renderAt(path, state);
    await userEvent.type(await screen.findByLabelText(/Discount code/), 'OLD10');
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }));
    expect(await screen.findByTestId('code-problem')).toHaveTextContent('This code has expired.');
    expect(screen.getByLabelText(/Discount code/)).not.toHaveAttribute('aria-invalid');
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
    await waitFor(() => {
      expect(backend.recorded.find((r) => r.path.endsWith('/checkout'))?.body).toEqual({
        buyerEmail: 'bob@globex.example',
        buyerName: 'Bob',
      });
    });
    expect(await screen.findByText('Preparing your payment…')).toBeInTheDocument();
    state.payment = {
      paymentId: 'p1',
      orderId,
      state: 'Pending',
      amountInCents: 9000,
      currency: 'EUR',
      redirectUrl: 'http://psp.test/sessions/s1',
      isRefundRequested: false,
      startedAt: new Date().toISOString(),
      version: 1,
    };
    expect(
      await screen.findByRole('link', { name: 'Pay at the payment provider' }, { timeout: 5000 }),
    ).toHaveAttribute('href', 'http://psp.test/sessions/s1');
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
    await waitFor(() => {
      expect(backend.recorded.some((r) => r.path.endsWith('/cancel'))).toBe(true);
    });
  });

  it.each([
    ['removing a discount code', ['Remove code'], '/discount-code'],
    ['cancelling the order', ['Cancel order', 'Yes, cancel'], '/cancel'],
  ])('shows why %s failed', async (_, buttons, action) => {
    const discount = { kind: 'Code', code: 'WELCOME10', percentage: 10, amountInCents: 900 };
    const state = newState({ order: orderOf({ discount, totalInCents: 8100 }) });
    const { backend } = await renderAt(path, state);
    state.intercept = (request) =>
      request.method !== 'GET' && request.url.endsWith(action)
        ? backend.problem(422, 'Unprocessable', 'The order is already being paid.')
        : undefined;

    for (const name of buttons) {
      await userEvent.click(await screen.findByRole('button', { name }));
    }

    expect(await screen.findByRole('alert')).toHaveTextContent('The order is already being paid.');
  });
});
