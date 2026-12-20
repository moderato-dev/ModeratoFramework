import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { demoFeature, demoMessages } from '../src/index.js';

const items = [
  { id: '7c9e6679-7425-40de-944b-e07fc1f90ae7', name: 'Ada', version: 1 },
  { id: '9b2e1c55-0d6f-4a8e-b0a4-2f3c1d9e8a10', name: 'Grace', version: 3 },
];

/** A fake backend: list with search, detail with ETag. */
function backend(request: Request): Promise<Response> {
  const url = new URL(request.url);
  if (url.pathname === '/api/demo') {
    const search = url.searchParams.get('search') ?? '';
    const found = items.filter((i) => i.name.toLowerCase().includes(search.toLowerCase()));
    return Promise.resolve(
      Response.json({ items: found, page: 1, pageSize: 25, totalItems: found.length, totalPages: 1 }),
    );
  }
  const item = items.find((i) => url.pathname === `/api/demo/${i.id}`);
  return Promise.resolve(
    item
      ? Response.json(item, { headers: { ETag: `"${String(item.version)}"` } })
      : Response.json({ status: 404, title: 'Not Found' }, { status: 404 }),
  );
}

async function renderAt(path: string) {
  const i18n = await createI18n({ language: 'en', namespaces: [demoMessages] });
  return testApp({
    features: [demoFeature],
    components: tailwindComponents,
    fetch: backend,
    path,
    i18n,
    user: { permissions: ['demo.read'] },
  });
}

describe('Demo', () => {
  it('lists the items with their count', async () => {
    render((await renderAt('/demo')).element);
    expect(await screen.findByRole('heading', { level: 1, name: 'Demo' })).toBeInTheDocument();
    expect(await screen.findByText('2 items')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Grace' })).toBeInTheDocument();
  });

  it('searches through the URL', async () => {
    const { element, router } = await renderAt('/demo');
    render(element);
    await userEvent.type(await screen.findByRole('searchbox', { name: 'Search' }), 'gra');
    expect(await screen.findByText('1 item')).toBeInTheDocument();
    expect(router.state.location.search).toMatchObject({ q: 'gra', page: 1 });
  });

  it('opens the details of an item', async () => {
    render((await renderAt('/demo')).element);
    await userEvent.click(await screen.findByRole('link', { name: 'Ada' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Ada' })).toBeInTheDocument();
  });
});
