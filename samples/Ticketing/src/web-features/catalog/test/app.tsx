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
type Performance = ReturnType<typeof performance>;
export const onSale = performance('0197a3a0-0000-7000-8000-0000000000a1', 'Spring Gala', 'OnSale');
export const draft = performance(
  '0197a3a0-0000-7000-8000-0000000000a2',
  'Secret Rehearsal',
  'Draft',
);
export const cancelled = performance(
  '0197a3a0-0000-7000-8000-0000000000a3',
  'Rained Out',
  'Cancelled',
);

/** Answers a performances lookup as the API does: only the state asked for, one page of it. */
async function findIn(performances: Performance[], request: Request): Promise<Response> {
  const query = (await request.json()) as { state?: string; page: number; pageSize: number };
  const found = performances.filter((p) => !query.state || p.state === query.state);
  const start = (query.page - 1) * query.pageSize;
  return Response.json({
    items: found.slice(start, start + query.pageSize),
    page: query.page,
    pageSize: query.pageSize,
    totalItems: found.length,
    totalPages: Math.ceil(found.length / query.pageSize),
  });
}

const respond =
  (performances: Performance[]) =>
  (request: Request): Promise<Response> => {
    const { pathname: path } = new URL(request.url);
    if (request.method === 'QUERY' && path === '/api/catalog/performances') {
      return findIn(performances, request);
    }
    if (path === `/api/catalog/performances/${onSale.performanceId}`) {
      const prices = [
        { zone: 'Stalls', ticketType: 'Adult', priceInCents: 5000 },
        { zone: 'Stalls', ticketType: 'Student', priceInCents: 3000 },
        { zone: 'Balcony', ticketType: 'Adult', priceInCents: 3500 },
      ];
      return Promise.resolve(
        Response.json({ ...onSale, prices, version: 2 }, { headers: { ETag: '"2"' } }),
      );
    }
    return Promise.resolve(Response.json({ status: 404, title: 'Not Found' }, { status: 404 }));
  };

export async function renderAt(
  path: string,
  permissions: string[] = ['catalog.read', 'reservations.orders.place'],
  language = 'en',
  performances: Performance[] = [onSale, draft, cancelled],
) {
  const i18n = await createI18n({ language, namespaces: [catalogMessages] });
  const app = testApp({
    features: [catalogFeature],
    components: tailwindComponents,
    fetch: respond(performances),
    path,
    i18n,
    user: { permissions },
  });
  render(app.element);
  return app;
}
