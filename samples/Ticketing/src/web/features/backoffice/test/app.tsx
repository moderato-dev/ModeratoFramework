import { defaultPageSize } from '@moderato-dev/api';
import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { render } from '@testing-library/react';
import { backofficeFeature, backofficeMessages } from '../src/index.js';

export const hallId = '0197a3a0-0000-7000-8000-000000000001';
export const performanceId = '0197a3a0-0000-7000-8000-0000000000a1';
export const paymentId = '0197a3a0-0000-7000-8000-0000000000c1';
export const soon = new Date(Date.now() + 86_400_000).toISOString();

interface Call {
  method: string;
  path: string;
  search: Record<string, string>;
  headers: Headers;
  body: unknown;
}

export function fakeHost(overrides: { performanceState?: string; payments?: unknown[] } = {}) {
  const calls: Call[] = [];
  const paged = (items: unknown[]) =>
    Response.json({
      items,
      page: 1,
      pageSize: defaultPageSize,
      totalItems: items.length,
      totalPages: 1,
    });
  const performance = () => ({
    performanceId,
    hallId,
    title: 'Spring Gala',
    startsAt: soon,
    endsAt: soon,
    state: overrides.performanceState ?? 'Draft',
    prices: [{ zone: 'Stalls', ticketType: 'Adult', priceInCents: 5000 }],
    version: 4,
  });
  async function fetch(request: Request): Promise<Response> {
    const { pathname: path, searchParams } = new URL(request.url);
    const text = request.method === 'GET' ? '' : await request.clone().text();
    calls.push({
      method: request.method,
      path,
      search: Object.fromEntries(searchParams),
      headers: request.headers,
      body: text ? (JSON.parse(text) as unknown) : undefined,
    });
    if (request.method === 'GET' && path === '/api/catalog/halls') {
      return paged([{ hallId, name: 'Main Hall', capacity: 60 }]);
    }
    if (request.method === 'GET' && path === `/api/catalog/halls/${hallId}`) {
      return Response.json({
        hallId,
        name: 'Main Hall',
        capacity: 4,
        zones: [
          { name: 'Stalls', rows: [{ label: 'A', seats: ['A1', 'A2'] }] },
          { name: 'Balcony', rows: [{ label: 'B', seats: ['B1', 'B2'] }] },
        ],
        version: 1,
      });
    }
    if (request.method === 'POST' && path === '/api/catalog/halls') {
      return Response.json({ hallId }, { status: 201 });
    }
    if (request.method === 'QUERY' && path === '/api/catalog/performances') {
      return paged([
        {
          performanceId,
          hallId,
          title: 'Spring Gala',
          startsAt: soon,
          endsAt: soon,
          state: overrides.performanceState ?? 'Draft',
        },
      ]);
    }
    if (request.method === 'POST' && path === '/api/catalog/performances') {
      return Response.json({ performanceId }, { status: 201 });
    }
    if (request.method === 'GET' && path === `/api/catalog/performances/${performanceId}`) {
      return Response.json(performance(), { headers: { ETag: '"4"' } });
    }
    if (request.method === 'PUT' && path.endsWith('/price-list')) {
      return Response.json(performance(), { headers: { ETag: '"5"' } });
    }
    if (request.method === 'POST' && /\/(put-on-sale|cancel|deactivate)$/.test(path)) {
      return new Response(null, { status: 204 });
    }
    if (request.method === 'QUERY' && path === '/api/reservations/discount-codes') {
      return paged([
        {
          discountCodeId: 'dc1',
          code: 'WELCOME10',
          percentage: 10,
          validFrom: soon,
          validUntil: soon,
          maxRedemptions: 100,
          redemptions: 3,
          performanceId: null,
          performanceTitle: null,
          isActive: true,
        },
        {
          discountCodeId: 'dc3',
          code: 'GALA5',
          percentage: 5,
          validFrom: soon,
          validUntil: soon,
          maxRedemptions: 10,
          redemptions: 0,
          performanceId,
          performanceTitle: 'Spring Gala',
          isActive: true,
        },
      ]);
    }
    if (request.method === 'POST' && path === '/api/reservations/discount-codes') {
      return Response.json({ discountCodeId: 'dc2', code: 'SPRING20' }, { status: 201 });
    }
    if (request.method === 'QUERY' && path === '/api/payments') {
      return paged(
        overrides.payments ?? [
          {
            paymentId,
            orderId: hallId,
            customerId: 'u1',
            state: 'Succeeded',
            amountInCents: 9000,
            currency: 'EUR',
            startedAt: soon,
          },
        ],
      );
    }
    if (request.method === 'POST' && path.endsWith('/refund')) {
      return Response.json({ paymentId }, { status: 202 });
    }
    return Response.json({ status: 404, title: 'Not Found' }, { status: 404 });
  }
  return { fetch, calls };
}

export async function renderAt(
  path: string,
  host = fakeHost(),
  permissions = [
    'catalog.halls.manage',
    'catalog.performances.manage',
    'reservations.discounts.manage',
    'payments.read',
    'payments.refund',
  ],
  language = 'en',
) {
  const i18n = await createI18n({ language, namespaces: [backofficeMessages] });
  const app = testApp({
    features: [backofficeFeature],
    fetch: host.fetch,
    path,
    i18n,
    user: { permissions },
  });
  render(app.element);
  return { ...app, host };
}
