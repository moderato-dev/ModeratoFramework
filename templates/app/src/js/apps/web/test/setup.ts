import '@testing-library/jest-dom/vitest';
//#if (signIn)
import type { BffUserResponse } from '@moderato-dev/shell';
//#endif
import { cleanup, configure } from '@testing-library/react';
//#if (signIn)
import { http, HttpResponse } from 'msw';
//#endif
import { setupServer } from 'msw/node';
import { afterAll, afterEach, beforeAll } from 'vitest';

configure({ asyncUtilTimeout: 4000 });   // the first lazy route of a run can take longer than the default second

//#if (signIn)
const user: BffUserResponse = { sub: 'user-1', name: 'Test User', permissions: [], logoutUrl: '/bff/logout?sid=test' };

/** The BFF as the host answers it (contract of @moderato-dev/shell); MSW is for tests only, development talks to the host. */
export const server = setupServer(http.get('*/bff/user', () => HttpResponse.json(user)));
//#else
/** The host's API for tests (no sign-in: no BFF); MSW is for tests only, development talks to the host. Add handlers per test. */
export const server = setupServer();
//#endif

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

// jsdom: no scrollIntoView, no <dialog> methods (the Dialog contract calls them).
HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
  this.setAttribute('open', '');
};
HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
  this.removeAttribute('open');
};
Element.prototype.scrollIntoView = function scrollIntoView() {};
