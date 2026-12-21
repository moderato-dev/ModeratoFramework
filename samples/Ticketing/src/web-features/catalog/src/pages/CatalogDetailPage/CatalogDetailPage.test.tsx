import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { onSale, renderAt } from '../../../test/app.js';

describe('The performances on sale', () => {
  it('opens a performance with its price list per zone and ticket type', async () => {
    await renderAt('/catalog');
    await userEvent.click(await screen.findByRole('link', { name: 'Spring Gala' }));
    expect(
      await screen.findByRole('heading', { level: 1, name: 'Spring Gala' }),
    ).toBeInTheDocument();
    const prices = await screen.findByRole('grid', { name: 'Price list' });
    expect(within(prices).getByRole('gridcell', { name: '€30.00' })).toBeInTheDocument();
    expect(within(prices).getAllByRole('row')).toHaveLength(4);
  });

  it('offers to choose seats to a buyer', async () => {
    await renderAt(`/catalog/${onSale.performanceId}`);
    expect(await screen.findByRole('link', { name: 'Choose seats' })).toHaveAttribute(
      'href',
      `/booking/performances/${onSale.performanceId}`,
    );
  });

  it('does not offer to choose seats to someone who may not place orders', async () => {
    await renderAt(`/catalog/${onSale.performanceId}`, ['catalog.read']);
    await screen.findByRole('heading', { level: 1, name: 'Spring Gala' });
    expect(screen.queryByRole('link', { name: 'Choose seats' })).not.toBeInTheDocument();
  });

  it('shows an unknown performance as not found', async () => {
    await renderAt('/catalog/0197a3a0-0000-7000-8000-0000000000ff');
    expect(await screen.findByText('Page not found')).toBeInTheDocument();
  });
});
