import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { performanceId, fakeHost, renderAt } from '../../../test/app.js';

describe('Performances', () => {
  it('edits the price list of a draft with If-Match and puts it on sale', async () => {
    const { host } = await renderAt(`/backoffice/performances/${performanceId}`);
    const adult = await screen.findByLabelText(/Stalls · Adult/);
    expect(adult).toHaveValue('€50.00');
    await userEvent.type(await screen.findByLabelText(/Balcony · Student/), '25');
    await userEvent.click(screen.getByRole('button', { name: 'Save price list' }));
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
    await userEvent.click(screen.getByRole('button', { name: 'Put on sale' }));
    await waitFor(() => {
      expect(host.calls.some((c) => c.path.endsWith('/put-on-sale'))).toBe(true);
    });
  });

  it('asks before leaving a price list with unsaved changes', async () => {
    const { router } = await renderAt(`/backoffice/performances/${performanceId}`);
    await userEvent.type(await screen.findByLabelText(/Balcony · Student/), '25');
    await userEvent.tab(); // a number field commits on blur
    void router.navigate({ to: '/backoffice/performances' });
    const dialog = await screen.findByRole('alertdialog', { name: 'Leave without saving?' });
    await userEvent.click(within(dialog).getByRole('button', { name: 'Stay' }));
    expect(router.state.location.pathname).toBe(`/backoffice/performances/${performanceId}`);
  });

  it('cancels a performance on sale only after confirmation', async () => {
    const { host } = await renderAt(
      `/backoffice/performances/${performanceId}`,
      fakeHost({ performanceState: 'OnSale' }),
    );
    await userEvent.click(await screen.findByRole('button', { name: 'Cancel performance' }));
    expect(host.calls.some((c) => c.path.endsWith('/cancel'))).toBe(false);
    await userEvent.click(await screen.findByRole('button', { name: 'Yes, cancel it' }));
    await waitFor(() => {
      expect(host.calls.some((c) => c.path.endsWith('/cancel'))).toBe(true);
    });
  });
});
