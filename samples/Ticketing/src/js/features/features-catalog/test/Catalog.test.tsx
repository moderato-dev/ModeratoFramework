import { createI18n } from '@moderato/i18n';
import { testApp } from '@moderato/shell/testing';
import { tailwindComponents } from '@moderato/ui-tailwind';
import { render, screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { catalogFeature, catalogMessages } from '../src/index.js';

const hallId = '0197a3a0-0000-7000-8000-000000000001';
const tomorrow = new Date(Date.now() + 86_400_000).toISOString();
const performance = (id: string, title: string, state: string) => ({
  performanceId: id,
  hallId,
  title,
  startsAt: tomorrow,
  endsAt: new Date(Date.now() + 90_000_000).toISOString(),
  state,
});
const onSale = performance('0197a3a0-0000-7000-8000-0000000000a1', 'Spring Gala', 'OnSale');
const draft = performance('0197a3a0-0000-7000-8000-0000000000a2', 'Secret Rehearsal', 'Draft');
const cancelled = performance('0197a3a0-0000-7000-8000-0000000000a3', 'Rained Out', 'Cancelled');

/** A fake backend: the performance lookup (QUERY) and one performance with its price list. */
function backend(request: Request): Promise<Response> {
  const path = new URL(request.url).pathname.replace('/api', ''); // testApp's base URL (http://localhost/api), as in the other features
  if (request.method === 'QUERY' && path === '/api/catalog/performances') {
    const items = [onSale, draft, cancelled];
    return Promise.resolve(Response.json({ items, page: 1, pageSize: 100, totalItems: items.length, totalPages: 1 }));
  }
  if (path === `/api/catalog/performances/${onSale.performanceId}`) {
    const prices = [
      { zone: 'Stalls', ticketType: 'Adult', priceInCents: 5000 },
      { zone: 'Stalls', ticketType: 'Student', priceInCents: 3000 },
      { zone: 'Balcony', ticketType: 'Adult', priceInCents: 3500 },
    ];
    return Promise.resolve(Response.json({ ...onSale, prices, version: 2 }, { headers: { ETag: '"2"' } }));
  }
  return Promise.resolve(Response.json({ status: 404, title: 'Not Found' }, { status: 404 }));
}

async function renderAt(path: string, permissions: string[] = ['catalog.read', 'reservations.orders.place'], language = 'en') {
  const i18n = await createI18n({ language, namespaces: [catalogMessages] });
  const app = testApp({ features: [catalogFeature], components: tailwindComponents, fetch: backend, path, i18n, user: { permissions } });
  render(app.element);
  return app;
}

describe('The performances on sale', () => {
  it('lists the performances on sale, not drafts or cancelled ones', async () => {
    await renderAt('/catalog');
    expect(await screen.findByRole('link', { name: 'Spring Gala' })).toBeInTheDocument();
    expect(screen.queryByText('Secret Rehearsal')).not.toBeInTheDocument();
    expect(screen.queryByText('Rained Out')).not.toBeInTheDocument();
  });

  it('says so when nothing is on sale', async () => {
    const i18n = await createI18n({ language: 'en', namespaces: [catalogMessages] });
    const empty = (request: Request) =>
      request.method === 'QUERY'
        ? Promise.resolve(Response.json({ items: [draft], page: 1, pageSize: 100, totalItems: 1, totalPages: 1 }))
        : backend(request);
    render(testApp({ features: [catalogFeature], components: tailwindComponents, fetch: empty, path: '/catalog', i18n, user: { permissions: ['catalog.read'] } }).element);
    expect(await screen.findByText('Nothing on sale right now')).toBeInTheDocument();
  });

  it('opens a performance with its price list per zone and ticket type', async () => {
    await renderAt('/catalog');
    await userEvent.click(await screen.findByRole('link', { name: 'Spring Gala' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Spring Gala' })).toBeInTheDocument();
    const prices = await screen.findByRole('grid', { name: 'Price list' });
    expect(within(prices).getByRole('gridcell', { name: '€30.00' })).toBeInTheDocument();
    expect(within(prices).getAllByRole('row')).toHaveLength(4);
  });

  it('offers to choose seats to a buyer', async () => {
    await renderAt(`/catalog/${onSale.performanceId}`);
    expect(await screen.findByRole('link', { name: 'Choose seats' })).toHaveAttribute('href', `/booking/performances/${onSale.performanceId}`);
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

  it('speaks Dutch', async () => {
    await renderAt('/catalog', ['catalog.read'], 'nl');
    expect(await screen.findByRole('heading', { level: 1, name: 'Voorstellingen' })).toBeInTheDocument();
  });
});
