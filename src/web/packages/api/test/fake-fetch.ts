/** A recording fetch: answers by `METHOD /path` with JSON (or a Response factory). */
export interface Recorded {
  method: string;
  url: URL;
  headers: Headers;
  body: unknown;
}

type Answer =
  | { status?: number; body?: unknown; headers?: Record<string, string>; contentType?: string }
  | (() => Response);

export function fakeFetch(routes: Record<string, Answer | Answer[]>) {
  const calls: Recorded[] = [];
  const counters = new Map<string, number>();
  const fetch = async (input: Request): Promise<Response> => {
    const url = new URL(input.url);
    const text = await input.text();
    calls.push({
      method: input.method,
      url,
      headers: input.headers,
      body: text ? (JSON.parse(text) as unknown) : undefined,
    });
    const route = `${input.method} ${url.pathname}`;
    const configured = routes[route];
    if (!configured) {
      return new Response(null, { status: 404 });
    }
    const index = counters.get(route) ?? 0;
    counters.set(route, index + 1);
    const answer = Array.isArray(configured)
      ? (configured[Math.min(index, configured.length - 1)] as Answer)
      : configured;
    if (typeof answer === 'function') {
      return answer();
    }
    const status = answer.status ?? 200;
    const isProblem = status >= 400;
    return new Response(answer.body === undefined ? null : JSON.stringify(answer.body), {
      status,
      headers: {
        'content-type':
          answer.contentType ?? (isProblem ? 'application/problem+json' : 'application/json'),
        ...answer.headers,
      },
    });
  };
  return { fetch, calls };
}
