import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { hallId, paymentId, soon, fakeHost, renderAt } from '../../../test/app.js';

describe('Payments', () => {
  it('refunds a succeeded payment with a reason', async () => {
    const { host } = await renderAt('/backoffice/payments');
    await userEvent.click(await screen.findByTestId(`refund-${paymentId}`));
    const dialog = await screen.findByRole('alertdialog');
    await userEvent.click(within(dialog).getByTestId('confirm-refund'));
    await waitFor(() => {
      expect(within(dialog).getByTestId('refund-reason')).toHaveAccessibleDescription(
        'Enter a reason.',
      );
    });
    await userEvent.type(within(dialog).getByTestId('refund-reason'), 'Buyer asked');
    await userEvent.click(within(dialog).getByTestId('confirm-refund'));
    await waitFor(() => {
      expect(host.calls.find((c) => c.path.endsWith('/refund'))?.body).toEqual({
        reason: 'Buyer asked',
      });
    });
    expect(
      host.calls.find((c) => c.path.endsWith('/refund'))?.headers.get('Idempotency-Key'),
    ).toBeTruthy();
  });

  it('offers no refund for a payment that did not succeed', async () => {
    const payments = [
      {
        paymentId,
        orderId: hallId,
        customerId: 'u1',
        state: 'Failed',
        amountInCents: 9000,
        currency: 'EUR',
        startedAt: soon,
      },
    ];
    await renderAt('/backoffice/payments', fakeHost({ payments }));
    await screen.findByTestId('payment-status-Failed');
    expect(screen.queryByTestId(`refund-${paymentId}`)).not.toBeInTheDocument();
  });

  it('offers no refund without the refund permission', async () => {
    await renderAt('/backoffice/payments', fakeHost(), ['payments.read']);
    await screen.findByTestId('payment-status-Succeeded');
    expect(screen.queryByTestId(`refund-${paymentId}`)).not.toBeInTheDocument();
  });
});
