import '@testing-library/jest-dom/vitest';
import type { BffUserResponse } from '@moderato-dev/shell';
import { cleanup } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll } from 'vitest';

const user: BffUserResponse = {
  sub: 'user-1',
  name: 'Test User',
  tenantId: '0193f000-0000-7000-8000-000000000002',
  tenantSlug: 'globex-live',
  permissions: ['catalog.read', 'reservations.orders.place'],
  logoutUrl: '/bff/logout?sid=test',
};

export const server = setupServer(
  http.get('*/bff/user', () => HttpResponse.json(user)),
  // Whether the navigation has the audit log.
  http.get('*/api/moderato/audit/access', () =>
    HttpResponse.json({ modules: [], hasUnits: false, hasUserNames: false }),
  ),
);

beforeAll(() => {
  server.listen({ onUnhandledFrame: 'error' });
});
afterEach(() => {
  cleanup();
  server.resetHandlers();
});
afterAll(() => {
  server.close();
});

// jsdom: no scrollIntoView.
Element.prototype.scrollIntoView = function scrollIntoView() {};
