type Answer = (() => Response) | Readonly<Record<string, unknown>>;

/** The account page with one more endpoint or two; `answers` by the end of the path, `calls` what was sent. */
export function accountBackend(answers: Record<string, Answer>) {
  const calls: { path: string; body: unknown }[] = [];
  const account = {
    name: 'Ada Lovelace',
    isNameReadOnly: false,
    languages: ['en'],
    fields: [],
    hasAvatars: false,
    canChangeEmail: false,
    logins: [],
    version: 1,
  };
  const none = { items: [], page: 1, pageSize: 10, totalItems: 0, totalPages: 0 };
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname } = new URL(request.url);
    const path = pathname.replace(/^.*\/account/, '');
    const text = request.method === 'GET' ? '' : await request.text();
    const body = text ? (JSON.parse(text) as unknown) : undefined;
    if (request.method !== 'GET') {
      calls.push({ path, body });
    }
    const answer = answers[`${request.method} ${path}`];
    if (typeof answer === 'function') {
      return answer();
    }
    return Response.json(answer ?? (path === '/sessions' ? none : account));
  };
  return { fetch, calls };
}

export const wrongPassword = () =>
  Response.json(
    {
      title: 'Validation',
      status: 400,
      errors: { currentPassword: ['This password is not right.'] },
    },
    { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
  );
