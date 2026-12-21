import { maxPageSize } from '@moderato-dev/api';
/** The feature in a test app, with a fake backend: shared by the page tests. */
import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { render } from '@testing-library/react';
import { catalogFeature, catalogMessages } from '../src/index.js';

export const hallId = '0197a3a0-0000-7000-8000-000000000001';
export const tomorrow = new Date(Date.now() + 86_400_000).toISOString();
export const performance = (id: string, title: string, state: string) => ({
  performanceId: id,
  hallId,
  title,
  startsAt: tomorrow,
  endsAt: new Date(Date.now() + 90_000_000).toISOString(),
  state,
});
export const onSale = performance('0197a3a0-0000-7000-8000-0000000000a1', 'Spring Gala', 'OnSale');
export const draft = performance('0197a3a0-0000-7000-8000-0000000000a2', 'Secret Rehearsal', 'Draft');
export const cancelled = performance('0197a3a0-0000-7000-8000-0000000000a3', 'Rained Out', 'Cancelled');

/** A fake backend: the performance lookup (QUERY) and one performance with its price list. */
export function backend(request: Request): Promise<Response> {
  const { pathname: path } = new URL(request.url);
  if (request.method === 'QUERY' && path === '/api/catalog/performances') {
    const items = [onSale, draft, cancelled];
    return Promise.resolve(Response.json({ items, page: 1, pageSize: maxPageSize, totalItems: items.length, totalPages: 1 }));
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

export async function renderAt(path: string, permissions: string[] = ['catalog.read', 'reservations.orders.place'], language = 'en') {
  const i18n = await createI18n({ language, namespaces: [catalogMessages] });
  const app = testApp({ features: [catalogFeature], components: tailwindComponents, fetch: backend, path, i18n, user: { permissions } });
  render(app.element);
  return app;
}
