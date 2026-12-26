import { retryAfterSeconds } from '@moderato-dev/i18n';

export interface SignInProblem {
  code: string;
  /** Over a rate limit (429), of the sign-in, the app or a gateway before it. */
  isRateLimited?: boolean;
  /** With `isRateLimited`: when to try again, if the server said so. */
  retryAfterSeconds?: number | undefined;
  reasons?: { code: string; description: string }[];
}

export type Answer<T> = { value: T } | { problem: SignInProblem };

const unknownCode = 'unknown';
// Not `httpStatus` of the api package: the sign-in bundle takes no api client (ADR-0069).
const tooManyRequests = 429;
const noContent = 204;

interface ProblemBody {
  code?: string;
  reasons?: SignInProblem['reasons'];
  // Of `identity.new-password-refused`.
  parameters?: { rules?: string[]; reason?: string };
}

function reasonsOf({ reasons, parameters }: ProblemBody): SignInProblem['reasons'] {
  return (
    reasons ?? parameters?.rules?.map((code) => ({ code, description: parameters.reason ?? '' }))
  );
}

async function problemOf(response: Response): Promise<SignInProblem> {
  const body = await response.json().then(
    (json) => (json ?? {}) as ProblemBody,
    (): ProblemBody => ({}), // a gateway answers without JSON
  );
  const reasons = reasonsOf(body);
  return {
    code: body.code ?? unknownCode,
    ...(reasons ? { reasons } : {}),
    ...(response.status === tooManyRequests
      ? { isRateLimited: true, retryAfterSeconds: retryAfterSeconds(response) }
      : {}),
  };
}

/** Asks the app's own server; with a body it is a POST. An answer without a body gives `undefined`. */
export async function request<T>(url: string, body?: object): Promise<Answer<T>> {
  try {
    const response = await fetch(url, {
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
    if (!response.ok) {
      return { problem: await problemOf(response) };
    }
    return {
      value: (response.status === noContent ? undefined : await response.json()) as T,
    };
  } catch {
    return { problem: { code: unknownCode } }; // no connection, or an answer that is not the server's
  }
}
