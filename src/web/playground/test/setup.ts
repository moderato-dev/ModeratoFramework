import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll } from 'vitest';
import { handlers } from '../src/mocks/handlers.js';

configure({ asyncUtilTimeout: 4000 }); // the first lazy route of a run can take longer than the default second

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
