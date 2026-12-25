import type { ApiRequestInit } from './fetch.js';
import { isApiProblem } from './problem.js';

const httpUnauthorized = 401;
const httpRequestTimeout = 408;
const httpTooManyRequests = 429;

// Nobody knows whether the server did it: no answer, a 5xx of a server or proxy, or the first call still runs. A 401 or
// 429 comes before the server looks at the key, so it says nothing about an earlier call with that key.
function isAnswerUnknown(error: unknown): boolean {
  return (
    !isApiProblem(error) ||
    error.kind === 'network' ||
    error.kind === 'server' ||
    error.status === httpUnauthorized ||
    error.status === httpRequestTimeout ||
    error.status === httpTooManyRequests ||
    error.code === 'idempotency.in-flight'
  );
}

/**
 * Runs the calls of one mutation with an `Idempotency-Key` per request. A call whose answer is unknown leaves its keys
 * for the next call with the same request; the retries of one call (same `variables` object) always share them.
 */
export function createAttempts() {
  const running = new WeakMap<object, Map<string, string>>();
  let unanswered: ReadonlyMap<string, string> | undefined;

  return async <Data>(
    variables: object,
    call: (init: ApiRequestInit) => Promise<Data>,
  ): Promise<Data> => {
    const keys = running.get(variables) ?? new Map<string, string>();
    running.set(variables, keys);
    const idempotencyKey = (request: string): string => {
      const key = keys.get(request) ?? unanswered?.get(request) ?? crypto.randomUUID();
      keys.set(request, key);
      return key;
    };
    const end = () => {
      running.delete(variables);
      unanswered = undefined;
    };
    try {
      const data = await call({ idempotencyKey });
      end();
      return data;
    } catch (error) {
      if (isAnswerUnknown(error)) {
        unanswered = new Map([...(unanswered ?? []), ...keys]);
      } else {
        end();
      }
      throw error;
    }
  };
}
