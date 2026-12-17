import { createI18n } from '@moderato/i18n';
import { testApp } from '@moderato/shell/testing';
import { tailwindComponents } from '@moderato/ui-tailwind';
import { render, screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { backofficeFeature, backofficeMessages } from '../src/index.js';

const hallId = '0197a3a0-0000-7000-8000-000000000001';
const performanceId = '0197a3a0-0000-7000-8000-0000000000a1';
const paymentId = '0197a3a0-0000-7000-8000-0000000000c1';
const soon = new Date(Date.now() + 86_400_000).toISOString();

interface Call {
  method: string;
  path: string;
  headers: Headers;
  body: unknown;
}

function fakeHost(overrides: { performanceState?: string; payments?: unknown[] } = {}) {
  const calls: Call[] = [];
  const paged = (items: unknown[]) => Response.json({ items, page: 1, pageSize: 25, totalItems: items.length, totalPages: 1 });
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
    const path = new URL(request.url).pathname.replace('/api', '');
    const text = request.method === 'GET' ? '' : await request.clone().text();
    calls.push({ method: request.method, path, headers: request.headers, body: text ? (JSON.parse(text) as unknown) : undefined });
    if (request.method === 'GET' && path === '/api/catalog/halls') return paged([{ hallId, name: 'Main Hall', capacity: 60 }]);
    if (request.method === 'GET' && path === `/api/catalog/halls/${hallId}`) {
      return Response.json({ hallId, name: 'Main Hall', capacity: 4, zones: [{ name: 'Stalls', rows: [{ label: 'A', seats: ['A1', 'A2'] }] }, { name: 'Balcony', rows: [{ label: 'B', seats: ['B1', 'B2'] }] }], version: 1 });
    }
    if (request.method === 'POST' && path === '/api/catalog/halls') return Response.json({ hallId }, { status: 201 });
    if (request.method === 'QUERY' && path === '/api/catalog/performances') {
      return paged([{ performanceId, hallId, title: 'Spring Gala', startsAt: soon, endsAt: soon, state: overrides.performanceState ?? 'Draft' }]);
    }
    if (request.method === 'POST' && path === '/api/catalog/performances') return Response.json({ performanceId }, { status: 201 });
    if (request.method === 'GET' && path === `/api/catalog/performances/${performanceId}`) return Response.json(performance(), { headers: { ETag: '"4"' } });
    if (request.method === 'PUT' && path.endsWith('/price-list')) return Response.json(performance(), { headers: { ETag: '"5"' } });
    if (request.method === 'POST' && /\/(put-on-sale|cancel|deactivate)$/.test(path)) return new Response(null, { status: 204 });
    if (request.method === 'QUERY' && path === '/api/reservations/discount-codes') {
      return paged([{ discountCodeId: 'dc1', code: 'WELCOME10', percentage: 10, validFrom: soon, validUntil: soon, maxRedemptions: 100, redemptions: 3, performanceId: null, isActive: true }]);
    }
    if (request.method === 'POST' && path === '/api/reservations/discount-codes') return Response.json({ discountCodeId: 'dc2', code: 'SPRING20' }, { status: 201 });
    if (request.method === 'QUERY' && path === '/api/payments') {
      return paged(overrides.payments ?? [{ paymentId, orderId: hallId, customerId: 'u1', state: 'Succeeded', amountInCents: 9000, currency: 'EUR', startedAt: soon }]);
    }
    if (request.method === 'POST' && path.endsWith('/refund')) return Response.json({ paymentId }, { status: 202 });
    return Response.json({ status: 404, title: 'Not Found' }, { status: 404 });
  }
  return { fetch, calls };
}

async function renderAt(path: string, host = fakeHost(), permissions = ['catalog.halls.manage', 'catalog.performances.manage', 'reservations.discounts.manage', 'payments.read', 'payments.refund'], language = 'en') {
  const i18n = await createI18n({ language, namespaces: [backofficeMessages] });
  const app = testApp({ features: [backofficeFeature], components: tailwindComponents, fetch: host.fetch, path, i18n, user: { permissions } });
  render(app.element);
  return { ...app, host };
}

describe('Halls', () => {
  it('lists the halls with their capacity', async () => {
    await renderAt('/backoffice/halls');
    expect(await screen.findByRole('rowheader', { name: 'Main Hall' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: '60' })).toBeInTheDocument();
  });

  it('creates a hall from rows and seats per row, sending an idempotency key', async () => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.type(await screen.findByLabelText(/Hall name/), 'Studio');
    await userEvent.type(screen.getByLabelText(/Zone name/), 'Floor');
    await userEvent.type(screen.getByLabelText(/Number of rows/), '2');
    await userEvent.type(screen.getByLabelText(/Seats per row/), '3');
    await userEvent.click(screen.getByRole('button', { name: 'Create hall' }));
    await waitFor(() => { expect(host.calls.some((c) => c.method === 'POST' && c.path === '/api/catalog/halls')).toBe(true); });
    const post = host.calls.find((c) => c.method === 'POST' && c.path === '/api/catalog/halls');
    expect(post?.body).toEqual({
      name: 'Studio',
      zones: [{ name: 'Floor', rows: [{ label: 'A', seats: ['A1', 'A2', 'A3'] }, { label: 'B', seats: ['B1', 'B2', 'B3'] }] }],
    });
    expect(post?.headers.get('Idempotency-Key')).toBeTruthy();
  });

  it('shows what is missing inline, without browser balloons, and sends nothing', async () => {
    const { host } = await renderAt('/backoffice/halls');
    await userEvent.click(await screen.findByRole('button', { name: 'Create hall' }));
    const name = await screen.findByLabelText(/Hall name/);
    await waitFor(() => { expect(name).toHaveAttribute('aria-invalid', 'true'); });
    expect(name).toHaveAccessibleDescription(/Enter a name for the hall./);
    expect(host.calls.some((c) => c.method === 'POST')).toBe(false);
  });
});

describe('Performances', () => {
  it('lists the performances with their state', async () => {
    await renderAt('/backoffice/performances');
    expect(await screen.findByRole('link', { name: 'Spring Gala' })).toHaveAttribute('href', `/backoffice/performances/${performanceId}`);
    expect(screen.getByText('Draft')).toBeInTheDocument();
  });

  it('asks for the hall and the date before it schedules a performance', async () => {
    const { host } = await renderAt('/backoffice/performances');
    await userEvent.type(await screen.findByLabelText(/Title/), 'Autumn Concert');
    await userEvent.type(screen.getByLabelText(/Start time/), '20:00');
    await userEvent.type(screen.getByLabelText(/End time/), '22:30');
    await userEvent.click(screen.getByRole('button', { name: 'Schedule performance' }));
    expect((await screen.findAllByText('Choose a hall.')).length).toBeGreaterThan(0);
    expect(host.calls.some((c) => c.method === 'POST' && c.path === '/api/catalog/performances')).toBe(false);
  });

  it('edits the price list of a draft with If-Match and puts it on sale', async () => {
    const { host } = await renderAt(`/backoffice/performances/${performanceId}`);
    const adult = await screen.findByLabelText(/Stalls · Adult/);
    expect(adult).toHaveValue('€50.00');
    await userEvent.type(await screen.findByLabelText(/Balcony · Student/), '25');
    await userEvent.click(screen.getByRole('button', { name: 'Save price list' }));
    await waitFor(() => { expect(host.calls.some((c) => c.method === 'PUT')).toBe(true); });
    const put = host.calls.find((c) => c.method === 'PUT');
    expect(put?.headers.get('If-Match')).toBe('"4"');
    expect(put?.body).toEqual({ prices: [{ zone: 'Stalls', ticketType: 'Adult', priceInCents: 5000 }, { zone: 'Balcony', ticketType: 'Student', priceInCents: 2500 }] });
    await userEvent.click(screen.getByRole('button', { name: 'Put on sale' }));
    await waitFor(() => { expect(host.calls.some((c) => c.path.endsWith('/put-on-sale'))).toBe(true); });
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
    const { host } = await renderAt(`/backoffice/performances/${performanceId}`, fakeHost({ performanceState: 'OnSale' }));
    await userEvent.click(await screen.findByRole('button', { name: 'Cancel performance' }));
    expect(host.calls.some((c) => c.path.endsWith('/cancel'))).toBe(false);
    await userEvent.click(await screen.findByRole('button', { name: 'Yes, cancel it' }));
    await waitFor(() => { expect(host.calls.some((c) => c.path.endsWith('/cancel'))).toBe(true); });
  });
});

describe('Discount codes', () => {
  it('lists codes with their redemptions and deactivates one', async () => {
    const { host } = await renderAt('/backoffice/discount-codes');
    expect(await screen.findByRole('rowheader', { name: 'WELCOME10' })).toBeInTheDocument();
    expect(screen.getByRole('gridcell', { name: '3 / 100' })).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Deactivate WELCOME10' }));
    await waitFor(() => { expect(host.calls.some((c) => c.path === '/api/reservations/discount-codes/dc1/deactivate')).toBe(true); });
  });

  it('refuses a code with unusual characters inline', async () => {
    await renderAt('/backoffice/discount-codes');
    await userEvent.type(await screen.findByLabelText(/^Code/), 'no spaces!');
    await userEvent.click(screen.getByRole('button', { name: 'Create code' }));
    const code = await screen.findByLabelText(/^Code/);
    await waitFor(() => { expect(code).toHaveAttribute('aria-invalid', 'true'); });
  });
});

describe('Payments', () => {
  it('refunds a succeeded payment with a reason', async () => {
    const { host } = await renderAt('/backoffice/payments');
    await userEvent.click(await screen.findByRole('button', { name: 'Refund' }));
    const dialog = await screen.findByRole('alertdialog');
    await userEvent.click(within(dialog).getByRole('button', { name: 'Refund payment' }));
    expect(await within(dialog).findByText('Enter a reason.')).toBeInTheDocument();
    await userEvent.type(within(dialog).getByLabelText(/Reason/), 'Buyer asked');
    await userEvent.click(within(dialog).getByRole('button', { name: 'Refund payment' }));
    await waitFor(() => { expect(host.calls.find((c) => c.path.endsWith('/refund'))?.body).toEqual({ reason: 'Buyer asked' }); });
    expect(host.calls.find((c) => c.path.endsWith('/refund'))?.headers.get('Idempotency-Key')).toBeTruthy();
  });

  it('offers no refund for a payment that did not succeed', async () => {
    const payments = [{ paymentId, orderId: hallId, customerId: 'u1', state: 'Failed', amountInCents: 9000, currency: 'EUR', startedAt: soon }];
    await renderAt('/backoffice/payments', fakeHost({ payments }));
    await screen.findByText('Failed');
    expect(screen.queryByRole('button', { name: 'Refund' })).not.toBeInTheDocument();
  });

  it('offers no refund without the refund permission', async () => {
    await renderAt('/backoffice/payments', fakeHost(), ['payments.read']);
    await screen.findByText('Succeeded');
    expect(screen.queryByRole('button', { name: 'Refund' })).not.toBeInTheDocument();
  });
});
