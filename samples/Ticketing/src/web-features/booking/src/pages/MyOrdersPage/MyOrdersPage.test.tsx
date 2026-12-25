import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { orderId, performanceId } from '../../../test/backend.js';
import { newState, renderAt } from '../../../test/app.js';

describe('My orders', () => {
  it('lists only my orders, asking the API for my customer id', async () => {
    const orders = [
      {
        orderId,
        performanceId,
        performanceTitle: 'Swan Lake',
        customerId: 'buyer-1',
        state: 'Paid',
        tickets: 2,
        totalInCents: 9000,
        placedAt: new Date().toISOString(),
        expiresAt: new Date().toISOString(),
      },
    ];
    const { backend } = await renderAt('/booking/orders', newState({ orders }));
    const order = await screen.findByTestId(`order-${orderId}`);
    expect(order).toHaveTextContent('€90.00');
    expect(order).toHaveAttribute('href', `/booking/orders/${orderId}`);
    expect(screen.getByRole('gridcell', { name: 'Swan Lake' })).toBeInTheDocument();
    expect(backend.recorded.find((r) => r.method === 'QUERY')?.body).toMatchObject({
      customerId: 'buyer-1',
    });
  });

  it('says so when there are no orders', async () => {
    await renderAt('/booking/orders', newState());
    expect(await screen.findByTestId('no-orders')).toHaveTextContent('You have no orders yet');
  });
});
