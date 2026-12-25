import { retryAfterSeconds } from '@moderato-dev/i18n';

/** A way to sign in outside this page; `displayName` is null when the app gave the provider no name. */
export interface SignInMethod {
  name: string;
  displayName: string | null;
  url: string;
}

/** What to show now: the server decides (`/bff/sign-in`), the page never does. */
export interface SignInState {
  /** `identifier`, `password`, the name of a step, or `done`. */
  step: string;
  hasLocalAccounts: boolean;
  methods: SignInMethod[];
  continueAs?: { name: string; url: string };
  userName?: string;
  /** What the step needs to know, e.g. the password rules. */
  data?: unknown;
  /** With `done`: where to go. */
  url?: string;
}

export interface SignInProblem {
  code: string;
  /** Over a rate limit (429), of the sign-in, the app or a gateway before it. */
  isRateLimited?: boolean;
  /** With `isRateLimited`: when to try again, if the server said so. */
  retryAfterSeconds?: number | undefined;
  reasons?: { code: string; description: string }[];
}

export type SignInAnswer = { state: SignInState } | { problem: SignInProblem };

export interface SignInFlow {
  show: () => Promise<SignInAnswer>;
  restart: () => Promise<SignInAnswer>;
  identify: (userName: string) => Promise<SignInAnswer>;
  checkPassword: (password: string) => Promise<SignInAnswer>;
  complete: (step: string, input: object) => Promise<SignInAnswer>;
}

const unknownProblem: SignInProblem = { code: 'unknown' };

async function problemOf(response: Response): Promise<SignInProblem> {
  const body = await response.json().then(
    (json) => (json ?? {}) as Partial<SignInProblem>,
    (): Partial<SignInProblem> => ({}), // a gateway answers without JSON
  );
  return {
    code: body.code ?? unknownProblem.code,
    ...(body.reasons ? { reasons: body.reasons } : {}),
    ...(response.status === 429
      ? { isRateLimited: true, retryAfterSeconds: retryAfterSeconds(response) }
      : {}),
  };
}

/** The sign-in API of the BFF. `base`: the tenant's path (`/t/acme`) or `''`; `search`: the query of the page. */
export function createSignInFlow(base: string, search: string): SignInFlow {
  const query = new URLSearchParams(search);
  const target = {
    returnUrl: query.get('returnUrl') ?? undefined,
    tenant: query.get('tenant') ?? undefined,
  };
  const send = async (path: string, body?: object): Promise<SignInAnswer> => {
    try {
      const response = await fetch(`${base}/bff/sign-in${path}`, {
        method: body ? 'POST' : 'GET',
        headers: {
          'X-CSRF': '1',
          Accept: 'application/json',
          ...(body ? { 'Content-Type': 'application/json' } : {}),
        },
        ...(body ? { body: JSON.stringify(body) } : {}),
        credentials: 'same-origin',
        cache: 'no-store',
      });
      return response.ok
        ? { state: (await response.json()) as SignInState }
        : { problem: await problemOf(response) };
    } catch {
      return { problem: unknownProblem }; // no connection, or an answer that is not the BFF's
    }
  };
  return {
    show: () => send(search),
    restart: () => send(`/restart${search}`, {}),
    identify: (userName) => send('/identifier', { userName, ...target }),
    checkPassword: (password) => send('/password', { password }),
    complete: (step, input) => send(`/steps/${encodeURIComponent(step)}${search}`, input),
  };
}
