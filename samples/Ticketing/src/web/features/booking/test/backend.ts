import { defaultPageSize } from '@moderato-dev/api';
export interface Recorded {
  method: string;
  path: string;
  headers: Headers;
  body: unknown;
}

export const performanceId = '0197a3a0-0000-7000-8000-0000000000a1';
export const orderId = '0197a3a0-0000-7000-8000-0000000000b1';

export const seat = (label: string, state = 'Free') => ({
  seat: label,
  row: 'A',
  zone: 'Stalls',
  state,
});
export const seatMapOf = (states: Record<string, string> = {}, count = 10) => ({
  performanceId,
  startsAt: new Date(Date.now() + 86_400_000).toISOString(),
  priceLevel: 'High',
  occupancyPercentage: 62,
  maxSeatsPerOrder: 8,
  seats: Array.from({ length: count }, (_, i) =>
    seat(`A${String(i + 1)}`, states[`A${String(i + 1)}`] ?? 'Free'),
  ),
  prices: [
    { zone: 'Stalls', ticketType: 'Adult', priceInCents: 6000 },
    { zone: 'Stalls', ticketType: 'Student', priceInCents: 3000 },
  ],
  version: 1,
});

export const orderOf = (overrides: Record<string, unknown> = {}) => ({
  orderId,
  performanceId,
  state: 'Pending',
  priceLevel: 'High',
  lines: [
    { seat: 'A1', row: 'A', zone: 'Stalls', ticketType: 'Adult', unitPriceInCents: 6000 },
    { seat: 'A2', row: 'A', zone: 'Stalls', ticketType: 'Student', unitPriceInCents: 3000 },
  ],
  subtotalInCents: 9000,
  totalInCents: 9000,
  currency: 'EUR',
  placedAt: new Date().toISOString(),
  expiresAt: new Date(Date.now() + 900_000).toISOString(),
  paidAt: null,
  discount: null,
  version: 1,
  ...overrides,
});

export interface FakeState {
  seatMap: ReturnType<typeof seatMapOf>;
  order: ReturnType<typeof orderOf>;
  payment: Record<string, unknown> | undefined;
  orders: unknown[];
  // Answers a request before the default routes; return undefined to fall through.
  intercept?: (request: Request, body: unknown) => Response | undefined;
}

export function createBackend(state: FakeState) {
  const recorded: Recorded[] = [];
  const problem = (status: number, title: string, detail: string, code?: string) =>
    Response.json(
      { status, title, detail, ...(code ? { code } : {}) },
      { status, headers: { 'Content-Type': 'application/problem+json' } },
    );

  async function fetch(request: Request): Promise<Response> {
    const url = new URL(request.url);
    const path = url.pathname;
    const text = request.method === 'GET' ? '' : await request.clone().text();
    const body: unknown = text ? JSON.parse(text) : undefined;
    recorded.push({ method: request.method, path, headers: request.headers, body });
    const intercepted = state.intercept?.(request, body);
    if (intercepted) {
      return intercepted;
    }

    if (request.method === 'GET' && path === `/api/catalog/performances/${performanceId}`) {
      return Response.json({
        performanceId,
        hallId: performanceId,
        title: 'Spring Gala',
        startsAt: state.seatMap.startsAt,
        endsAt: state.seatMap.startsAt,
        state: 'OnSale',
        prices: [],
        version: 1,
      });
    }
    if (
      request.method === 'GET' &&
      path === `/api/reservations/performances/${performanceId}/seat-map`
    ) {
      return Response.json(state.seatMap);
    }
    if (request.method === 'POST' && path === '/api/reservations/orders') {
      return Response.json(
        { orderId, totalInCents: 9000, expiresAt: state.order.expiresAt },
        { status: 201 },
      );
    }
    if (request.method === 'GET' && path === `/api/reservations/orders/${orderId}`) {
      return Response.json(state.order);
    }
    if (request.method === 'QUERY' && path === '/api/reservations/orders') {
      return Response.json({
        items: state.orders,
        page: 1,
        pageSize: defaultPageSize,
        totalItems: state.orders.length,
        totalPages: 1,
      });
    }
    if (request.method === 'POST' && path === `/api/reservations/orders/${orderId}/checkout`) {
      state.order = orderOf({ state: 'AwaitingPayment' });
      return new Response(null, { status: 204 });
    }
    if (request.method === 'POST' && /\/(cancel|discount-code)$/.test(path)) {
      return new Response(null, { status: 204 });
    }
    if (request.method === 'GET' && path === `/api/payments/orders/${orderId}/payment`) {
      return state.payment
        ? Response.json(state.payment)
        : problem(404, 'Not Found', 'No payment yet.');
    }
    return problem(404, 'Not Found', `Unexpected ${request.method} ${path}`);
  }
  return { fetch, recorded, problem };
}
