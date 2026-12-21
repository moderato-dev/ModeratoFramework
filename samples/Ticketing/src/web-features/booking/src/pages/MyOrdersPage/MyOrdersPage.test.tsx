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
        customerId: 'buyer-1',
        state: 'Paid',
        tickets: 2,
        totalInCents: 9000,
        placedAt: new Date().toISOString(),
        expiresAt: new Date().toISOString(),
      },
    ];
    const { backend } = await renderAt('/booking/orders', newState({ orders }));
    expect(await screen.findByRole('link', { name: /€90.00/ })).toHaveAttribute(
      'href',
      `/booking/orders/${orderId}`,
    );
    expect(backend.recorded.find((r) => r.method === 'QUERY')?.body).toMatchObject({
      customerId: 'buyer-1',
    });
  });

  it('says so when there are no orders', async () => {
    await renderAt('/booking/orders', newState());
    expect(await screen.findByText('You have no orders yet')).toBeInTheDocument();
  });
});
