import '@testing-library/jest-dom/vitest';
import type { BffUserResponse } from '@moderato-dev/shell';
import { cleanup } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll } from 'vitest';

const user: BffUserResponse = {
  sub: 'user-1',
  name: 'Test User',
  tenantId: 'globex-live',
  permissions: ['catalog.read', 'reservations.orders.place'],
  logoutUrl: '/bff/logout?sid=test',
};

/** The BFF as the host answers it (contract of @moderato-dev/shell); MSW is for tests only, development talks to the host. */
export const server = setupServer(http.get('*/bff/user', () => HttpResponse.json(user)));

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
