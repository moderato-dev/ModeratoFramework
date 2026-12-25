import { request, type SignInProblem } from './request.js';

export type { SignInProblem } from './request.js';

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
  /** With `password`: where to ask a new one, when the app has that. */
  forgotPasswordUrl?: string;
  /** What the step needs to know, e.g. the password rules. */
  data?: unknown;
  /** With `done`: where to go. */
  url?: string;
}

export type SignInAnswer = { state: SignInState } | { problem: SignInProblem };

export interface SignInFlow {
  show: () => Promise<SignInAnswer>;
  restart: () => Promise<SignInAnswer>;
  identify: (userName: string) => Promise<SignInAnswer>;
  checkPassword: (password: string) => Promise<SignInAnswer>;
  complete: (step: string, input: object) => Promise<SignInAnswer>;
}

/** The sign-in API of the BFF. `base`: the tenant's path (`/t/acme`) or `''`; `search`: the query of the page. */
export function createSignInFlow(base: string, search: string): SignInFlow {
  const query = new URLSearchParams(search);
  const target = {
    returnUrl: query.get('returnUrl') ?? undefined,
    tenant: query.get('tenant') ?? undefined,
  };
  const send = async (path: string, body?: object): Promise<SignInAnswer> => {
    const answer = await request<SignInState>(`${base}/bff/sign-in${path}`, body);
    return 'value' in answer ? { state: answer.value } : answer;
  };
  return {
    show: () => send(search),
    restart: () => send(`/restart${search}`, {}),
    identify: (userName) => send('/identifier', { userName, ...target }),
    checkPassword: (password) => send('/password', { password }),
    complete: (step, input) => send(`/steps/${encodeURIComponent(step)}${search}`, input),
  };
}
