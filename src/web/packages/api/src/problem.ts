const httpBadRequest = 400;
const httpUnauthorized = 401;
const httpForbidden = 403;
const httpNotFound = 404;
const httpTooManyRequests = 429;
const httpServerError = 500;

/**
 * `validation`: 400 with field `errors`; `unauthorized` / `forbidden`: 401 / 403; `business`: any other 4xx, with a
 * translated `detail`; `server`: 5xx or a body that is not Problem Details; `network`: no response.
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
  fieldErrors?: (FieldProblem & { field: string })[];
}

/** What is wrong with one field: text from `messageKey` + `parameters`, else the translated `detail`. */
export interface FieldProblem {
  messageKey?: string;
  parameters?: Record<string, unknown>;
  detail: string;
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

// `errors` too: a server or gateway without `fieldErrors` sends only texts.
function fieldErrorsOf(body: ProblemDetailsBody | undefined): Record<string, FieldProblem> {
  const found: Record<string, FieldProblem> = {};
  for (const { field, ...problem } of body?.fieldErrors ?? []) {
    found[toFieldName(field)] ??= problem;
  }
  for (const [field, [detail]] of Object.entries(body?.errors ?? {})) {
    if (detail !== undefined) {
      found[toFieldName(field)] ??= { detail };
    }
  }
  return found;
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
  /** camelCase field name (`holders[1].email`) → its first problem; `''` = the request as a whole. */
  readonly fieldErrors: Readonly<Record<string, FieldProblem>>;
  /** The answer, for its headers (the body is read); none for a network failure. */
  readonly response: Response | undefined;

  constructor(
    status: number,
    body: ProblemDetailsBody | undefined,
    options?: { cause?: unknown; response?: Response | undefined },
  ) {
    const isServer = status === 0 ? false : status >= httpServerError || !body;
    const fieldErrors = isServer ? {} : fieldErrorsOf(body);
    const kind: ApiProblemKind =
      status === 0
        ? 'network'
        : isServer
          ? 'server'
          : status === httpBadRequest && Object.keys(fieldErrors).length > 0
            ? 'validation'
            : status === httpUnauthorized
              ? 'unauthorized'
              : status === httpForbidden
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
    this.response = options?.response;
  }

  /** From a response status and its parsed body (anything that is not Problem Details counts as a server error). */
  static from(status: number, body: unknown, response?: Response): ApiProblem {
    const problem =
      isObject(body) && ('status' in body || 'title' in body || 'errors' in body || 'code' in body);
    return new ApiProblem(
      status,
      problem ? body : status < httpServerError && isObject(body) ? {} : undefined,
      { response },
    );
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

  /** Over a rate limit (429), of the app or of a gateway before it. */
  get isRateLimited(): boolean {
    return this.status === httpTooManyRequests;
  }

  get isNotFound(): boolean {
    return this.status === httpNotFound;
  }
}

export const isApiProblem = (error: unknown): error is ApiProblem => error instanceof ApiProblem;
