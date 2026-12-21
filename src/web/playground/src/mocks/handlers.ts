import type { BffUserResponse } from '@moderato-dev/shell';
import { http, HttpResponse } from 'msw';

/** The BFF and the demo API as the real backend answers them (contract of @moderato-dev/shell). */
const items = Array.from({ length: 42 }, (_, i) => ({
  id: `00000000-0000-4000-8000-${String(i + 1).padStart(12, '0')}`,
  name: `Demo item ${String(i + 1)}`,
  version: 1,
}));

const user: BffUserResponse = {
  sub: 'demo-user',
  name: 'Demo User',
  permissions: ['demo.read'],
  logoutUrl: '/bff/logout?sid=demo',
};

export const handlers = [
  http.get('*/bff/user', () => HttpResponse.json(user)),
  http.get('*/api/demo', ({ request }) => {
    const url = new URL(request.url);
    const page = Number(url.searchParams.get('page') ?? '1');
    const pageSize = Number(url.searchParams.get('pageSize') ?? '25');
    const search = (url.searchParams.get('search') ?? '').toLowerCase();
    const found = items.filter((item) => item.name.toLowerCase().includes(search));
    return HttpResponse.json({
      items: found.slice((page - 1) * pageSize, page * pageSize),
      page,
      pageSize,
      totalItems: found.length,
      totalPages: Math.max(1, Math.ceil(found.length / pageSize)),
    });
  }),
  http.get('*/api/demo/:id', ({ params }) => {
    const item = items.find((i) => i.id === params['id']);
    return item
      ? HttpResponse.json(item, { headers: { ETag: `"${String(item.version)}"` } })
      : HttpResponse.json(
          { status: 404, title: 'Not Found', code: 'Demo.NotFound', traceId: 'mock-trace' },
          { status: 404 },
        );
  }),
];
