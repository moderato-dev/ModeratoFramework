import { ApiProblem } from './problem.js';
import { fetchWithProgress, type ApiTransport } from './transport.js';

export interface ApiRequestInfo {
  method: string;
  path: string;
}

export interface ApiFetchOptions {
  /** Origin + base path of the API, e.g. `/api` behind the BFF, or a URL from the runtime config. */
  baseUrl: string;
  /** Default `fetchWithProgress` (tests pass their own). */
  fetch?: ApiTransport;
  /** BFF anti-forgery header sent on every call; `false` to disable. Default `X-CSRF: 1`. */
  csrf?: { header: string; value: string } | false;
  /** Every problem (4xx logging, 401 → login, telemetry). Aborted requests are not problems. */
  onProblem?: (problem: ApiProblem, request: ApiRequestInfo) => void;
}

/** The request init of every generated function: `RequestInit` plus the idempotency key of a retryable call. */
export interface ApiRequestInit extends RequestInit {
  /**
   * The key without quotes, sent as `Idempotency-Key` (any method); default a new key per POST. A function gets the
   * request (method, URL and body: what the server compares) and returns its key.
   */
  idempotencyKey?: string | ((request: string) => string);
  /** How many bytes of the `body` (a `Blob` or `File`) are sent, more than once while it is sent. */
  onUploadProgress?: (sentBytes: number) => void;
}

/** The signature the generated code expects as its fetch mutator. */
export type ApiFetch = <T = unknown>(url: string, init?: ApiRequestInit) => Promise<T>;

/**
 * `If-Match` for an update: the strong ETag `"<version>"` built from the `version` of the data you read
 * (or a version number; never an already quoted ETag). `setPriceList(id, body, ifMatch(performance))`.
 */
export function ifMatch(data: { readonly version: number } | number): {
  headers: { 'If-Match': string };
} {
  const version = typeof data === 'object' ? data.version : data;
  return { headers: { 'If-Match': `"${version}"` } };
}

// An RFC 9651 string, as draft-ietf-httpapi-idempotency-key-header asks.
const quoted = (key: string): string => `"${key.replace(/[\\"]/g, '\\$&')}"`;

const bodyIds = new WeakMap<object, string>();

// What makes two bodies the same request: the text, or for a file (its bytes are not read) the object itself.
function bodyKey(body: RequestInit['body']): string {
  if (typeof body !== 'object' || body === null) {
    return body ?? '';
  }
  const id = bodyIds.get(body) ?? crypto.randomUUID();
  bodyIds.set(body, id);
  return id;
}

const isAbort = (e: unknown): boolean => (e as { name?: unknown } | null)?.name === 'AbortError';

const notJson = Symbol('notJson');

// A 2xx that is not JSON is a server problem: apiFetch is for JSON APIs only (a file or text download uses fetch).
async function readBody(response: Response): Promise<unknown> {
  const text = await response.text();
  if (!text) {
    return undefined;
  }
  if (response.ok && !(response.headers.get('content-type') ?? '').includes('json')) {
    return notJson;
  }
  try {
    return JSON.parse(text) as unknown;
  } catch {
    return response.ok ? notJson : undefined;
  }
}

/** The fetch mutator of the generated client: `apiFetch = createApiFetch({ baseUrl: '/api' })`. */
export function createApiFetch(options: ApiFetchOptions): ApiFetch {
  const csrf = options.csrf ?? { header: 'X-CSRF', value: '1' };
  const send = options.fetch ?? fetchWithProgress;
  return async <T>(url: string, init: ApiRequestInit = {}): Promise<T> => {
    const { idempotencyKey, onUploadProgress, headers: extra, ...rest } = init;
    const method = (rest.method ?? 'GET').toUpperCase();
    const headers = new Headers(extra);
    if (csrf) {
      headers.set(csrf.header, csrf.value);
    }
    if (typeof rest.body === 'string' && !headers.has('Content-Type')) {
      headers.set('Content-Type', 'application/json');
    }
    const key =
      typeof idempotencyKey === 'function'
        ? idempotencyKey(`${method} ${url} ${bodyKey(rest.body)}`)
        : (idempotencyKey ?? (method === 'POST' ? crypto.randomUUID() : undefined));
    if (key && !headers.has('Idempotency-Key')) {
      headers.set('Idempotency-Key', quoted(key));
    }
    const info = { method, path: url };
    const upload =
      onUploadProgress && rest.body instanceof Blob
        ? { body: rest.body, onProgress: onUploadProgress }
        : undefined;
    let response: Response;
    let body: unknown;
    try {
      response = await send(
        new Request(options.baseUrl.replace(/\/$/, '') + url, {
          credentials: 'same-origin',
          ...rest,
          method,
          headers,
        }),
        upload,
      );
      body = await readBody(response);
    } catch (e) {
      if (isAbort(e)) {
        throw e;
      }
      const problem = ApiProblem.network(e);
      options.onProblem?.(problem, info);
      throw problem;
    }
    if (body === notJson) {
      const problem = ApiProblem.from(response.status, undefined, response);
      options.onProblem?.(problem, info);
      throw problem;
    }
    if (!response.ok) {
      const problem = ApiProblem.from(response.status, body, response);
      options.onProblem?.(problem, info);
      throw problem;
    }
    return body as T;
  };
}
