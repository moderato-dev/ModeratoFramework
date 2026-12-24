import { screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { performanceId, fakeHost, renderAt } from '../../../test/app.js';

describe('Performances', () => {
  it('edits the price list of a draft with If-Match and puts it on sale', async () => {
    const { host } = await renderAt(`/backoffice/performances/${performanceId}`);
    const adult = await screen.findByTestId('price-Stalls-Adult');
    expect(adult).toHaveValue('€50.00');
    await userEvent.type(await screen.findByTestId('price-Balcony-Student'), '25');
    await userEvent.click(screen.getByTestId('save-prices'));
    await waitFor(() => {
      expect(host.calls.some((c) => c.method === 'PUT')).toBe(true);
    });
    const put = host.calls.find((c) => c.method === 'PUT');
    expect(put?.headers.get('If-Match')).toBe('"4"');
    expect(put?.body).toEqual({
      prices: [
        { zone: 'Stalls', ticketType: 'Adult', priceInCents: 5000 },
        { zone: 'Balcony', ticketType: 'Student', priceInCents: 2500 },
      ],
    });
    await userEvent.click(screen.getByTestId('put-on-sale'));
    await waitFor(() => {
      expect(host.calls.some((c) => c.path.endsWith('/put-on-sale'))).toBe(true);
    });
  });

  it('refuses a price above the maximum at its field and sends nothing', async () => {
    const { host } = await renderAt(`/backoffice/performances/${performanceId}`);
    await userEvent.type(await screen.findByTestId('price-Balcony-Student'), '10001');
    await userEvent.click(screen.getByTestId('save-prices'));

    await waitFor(() => {
      expect(screen.getByTestId('price-Balcony-Student')).toHaveAccessibleDescription(
        'Enter a price from €0.00 to €10,000.00, or leave it empty.',
      );
    });
    expect(screen.getByTestId('price-Balcony-Student')).toHaveValue('€10,001.00');
    expect(host.calls.some((c) => c.method === 'PUT')).toBe(false);
  });

  it('saves the price that was typed, also between two steps', async () => {
    const { host } = await renderAt(`/backoffice/performances/${performanceId}`);
    await userEvent.type(await screen.findByTestId('price-Balcony-Student'), '12.30');
    await userEvent.click(screen.getByTestId('save-prices'));

    await waitFor(() => {
      expect(host.calls.find((c) => c.method === 'PUT')?.body).toMatchObject({
        prices: [{ priceInCents: 5000 }, { priceInCents: 1230 }],
      });
    });
  });

  it('asks before leaving a price list with unsaved changes', async () => {
    const { router } = await renderAt(`/backoffice/performances/${performanceId}`);
    await userEvent.type(await screen.findByTestId('price-Balcony-Student'), '25');
    await userEvent.tab(); // a number field commits on blur
    void router.navigate({ to: '/backoffice/performances' });
    await userEvent.click(await screen.findByTestId('unsaved-changes-stay'));
    expect(router.state.location.pathname).toBe(`/backoffice/performances/${performanceId}`);
  });

  it('cancels a performance on sale only after confirmation', async () => {
    const { host } = await renderAt(
      `/backoffice/performances/${performanceId}`,
      fakeHost({ performanceState: 'OnSale' }),
    );
    await userEvent.click(await screen.findByTestId('cancel-performance'));
    expect(host.calls.some((c) => c.path.endsWith('/cancel'))).toBe(false);
    await userEvent.click(await screen.findByTestId('confirm-cancel-performance'));
    await waitFor(() => {
      expect(host.calls.some((c) => c.path.endsWith('/cancel'))).toBe(true);
    });
  });
});
