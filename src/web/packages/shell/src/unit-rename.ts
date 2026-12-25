import type { ApiTransport } from '@moderato-dev/api';

/**
 * The server redirects a call at the former slug of a unit to the current one. The first answer tells so before the user
 * typed anything: the page then reopens at the current address (ADR-0065). Later answers never reload the page.
 */
export function withUnitRename(
  apiBasePath: string,
  isInUnit: boolean,
  fetch: ApiTransport,
  open: (url: string) => void = (url) => {
    window.location.replace(url);
  },
): ApiTransport {
  let isFirst = isInUnit;
  return async (request, upload) => {
    const mayMove = isFirst;
    isFirst = false;
    const response = await fetch(request, upload);
    const { pathname, search, hash } = window.location;
    const current =
      mayMove && response.redirected ? newBase(apiBasePath, request.url, response.url) : undefined;
    if (current !== undefined) {
      open(current + pathname.slice(apiBasePath.length) + search + hash);
    }
    return response;
  };
}

// The base the server answered at; `undefined` when only the base did not change, or more than the base did.
function newBase(base: string, requested: string, answered: string): string | undefined {
  const from = new URL(requested).pathname;
  const to = new URL(answered).pathname;
  const call = from.slice(base.length);
  return from.startsWith(`${base}/`) && to !== from && to.endsWith(call)
    ? to.slice(0, -call.length)
    : undefined;
}
