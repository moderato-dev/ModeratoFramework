/**
 * - `validation`: 400 with field `errors` (map them onto the form fields).
 * - `unauthorized` / `forbidden`: 401 / 403 (the shell redirects to login / shows no access).
 * - `business`: any other 4xx: translated `detail`, `code`, `messageKey`, `parameters` (404, 409, 412, 422…).
 * - `server`: 5xx or a body that is not Problem Details: generic message + `traceId` only.
 * - `network`: no response (offline, DNS, CORS).
 */
export type ApiProblemKind =
  'validation' | 'unauthorized' | 'forbidden' | 'business' | 'server' | 'network';

/** The RFC 9457 body as Moderato.AspNetCore.ProblemDetails writes it. */
export interface ProblemDetailsBody {
  type?: string | null;
  title?: string | null;
  status?: number | null;
  detail?: string | null;
  code?: string;
  messageKey?: string;
  parameters?: Record<string, unknown>;
  traceId?: string;
  errors?: Record<string, string[]>;
}

const isObject = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null;

/** `Holders[1].Email` → `holders[1].email`; `$.name` → `name`; `$` → `` (whole body). */
export function toFieldName(key: string): string {
  return key
    .replace(/^\$\.?/, '')
    .split('.')
    .map((segment) => segment.charAt(0).toLowerCase() + segment.slice(1))
    .join('.');
}

/** A failed API call. Thrown by every `@moderato-dev/api` call; TanStack Query puts it in `error`. */
export class ApiProblem extends Error {
  override readonly name = 'ApiProblem';
  readonly kind: ApiProblemKind;
  /** HTTP status; 0 for a network failure. */
  readonly status: number;
  readonly type: string | undefined;
  readonly title: string | undefined;
  /** Translated by the backend (business problems only; never for 5xx). */
  readonly detail: string | undefined;
  readonly code: string | undefined;
  readonly messageKey: string | undefined;
  readonly parameters: Readonly<Record<string, unknown>>;
  readonly traceId: string | undefined;
  /** Validation: camelCase field name → first message; `''` = the request as a whole. */
  readonly fieldErrors: Readonly<Record<string, string>>;

  constructor(status: number, body: ProblemDetailsBody | undefined, options?: { cause?: unknown }) {
    const isServer = status === 0 ? false : status >= 500 || !body;
    const fieldErrors: Record<string, string> = {};
    for (const [key, messages] of Object.entries(body?.errors ?? {})) {
      const first = messages[0];
      if (first !== undefined) {
        fieldErrors[toFieldName(key)] ??= first;
      }
    }
    const kind: ApiProblemKind =
      status === 0
        ? 'network'
        : isServer
          ? 'server'
          : status === 400 && Object.keys(fieldErrors).length > 0
            ? 'validation'
            : status === 401
              ? 'unauthorized'
              : status === 403
                ? 'forbidden'
                : 'business';
    const detail = isServer ? undefined : (body?.detail ?? undefined);
    super(detail ?? body?.title ?? (status === 0 ? 'Network error' : `HTTP ${status}`), options);
    this.kind = kind;
    this.status = status;
    this.type = isServer ? undefined : (body?.type ?? undefined);
    this.title = isServer ? undefined : (body?.title ?? undefined);
    this.detail = detail;
    this.code = isServer ? undefined : body?.code;
    this.messageKey = isServer ? undefined : body?.messageKey;
    this.parameters = isServer ? {} : (body?.parameters ?? {});
    this.traceId = body?.traceId;
    this.fieldErrors = fieldErrors;
  }

  /** From a response status and its parsed body (anything that is not Problem Details counts as a server error). */
  static from(status: number, body: unknown): ApiProblem {
    const problem =
      isObject(body) && ('status' in body || 'title' in body || 'errors' in body || 'code' in body);
    return new ApiProblem(status, problem ? body : status < 500 && isObject(body) ? {} : undefined);
  }

  static network(cause: unknown): ApiProblem {
    return new ApiProblem(0, undefined, { cause });
  }

  /**
   * A `ConcurrencyError` of Moderato.Results (code `concurrency.*`): `concurrency.conflict` (409, changed meanwhile) or
   * `concurrency.stale-version` (412, `If-Match` did not match): reload and retry. Another 409 (a `StateConflictError`)
   * is a business problem: show its `detail`.
   */
  get isConcurrencyConflict(): boolean {
    return this.code?.startsWith('concurrency.') ?? false;
  }

  get isNotFound(): boolean {
    return this.status === 404;
  }
}

export const isApiProblem = (error: unknown): error is ApiProblem => error instanceof ApiProblem;

/** The backend's translated `detail`, or `fallback` for a problem without one (server, network) or any other error. */
export const problemText = (error: unknown, fallback: string): string =>
  isApiProblem(error) && error.detail ? error.detail : fallback;

/** Anything but field validation: show it as a message (`Alert`), not at a field. */
export const isBusinessProblem = (error: unknown): boolean =>
  !isApiProblem(error) || error.kind !== 'validation';
