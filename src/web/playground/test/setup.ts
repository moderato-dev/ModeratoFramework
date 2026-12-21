import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll } from 'vitest';
import { handlers } from '../src/mocks/handlers.js';

/** The same mock as in development, in Node: tests run against the BFF and API contract. */
export const server = setupServer(...handlers);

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

// jsdom: <dialog> without the modal API, no scrollIntoView.
Element.prototype.scrollIntoView = function scrollIntoView() {};
