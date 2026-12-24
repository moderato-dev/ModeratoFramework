import { kebabOf, type FeatureNames } from '../names.js';

/** `test/app.tsx`: the feature in a test app, on a fake backend with the operations of the backend template. */
export function testBackend(n: FeatureNames, module: string, permission: string) {
  return `import { defaultPageSize } from '@moderato-dev/api';
import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { ${n.camel}Feature, ${n.camel}Messages } from '../src/index.js';

const items = [
  { id: '7c9e6679-7425-40de-944b-e07fc1f90ae7', name: 'Ada', version: 1 },
  { id: '9b2e1c55-0d6f-4a8e-b0a4-2f3c1d9e8a10', name: 'Grace', version: 3 },
];

function backend(request: Request): Promise<Response> {
  const url = new URL(request.url);
  if (url.pathname === '/api/${kebabOf(module)}/${n.kebab}') {
    const search = (url.searchParams.get('Search') ?? '').toLowerCase();
    const found = items.filter((item) => item.name.toLowerCase().includes(search));
    return Promise.resolve(Response.json({ items: found, page: 1, pageSize: defaultPageSize, totalItems: found.length, totalPages: 1 }));
  }
  const item = items.find(({ id }) => url.pathname === \`/api/${kebabOf(module)}/${n.kebab}/\${id}\`);
  return Promise.resolve(
    item
      ? Response.json(item, { headers: { ETag: \`"\${String(item.version)}"\` } })
      : Response.json({ status: 404, title: 'Not Found' }, { status: 404 }),
  );
}

export async function renderAt(path: string) {
  const i18n = await createI18n({ language: 'en', namespaces: [${n.camel}Messages] });
  return testApp({ features: [${n.camel}Feature], fetch: backend, path, i18n, user: { permissions: ['${permission}'] } });
}
`;
}

export function listPageTest(n: FeatureNames) {
  return `import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('${n.title}', () => {
  it('lists the items with their count', async () => {
    render((await renderAt('/${n.kebab}')).element);
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent('${n.title}');
    expect(await screen.findByTestId('item-count')).toHaveTextContent('2');
    expect(screen.getByRole('rowheader', { name: 'Grace' })).toBeInTheDocument();
  });

  it('searches through the URL', async () => {
    const { element, router } = await renderAt('/${n.kebab}');
    render(element);
    await userEvent.type(await screen.findByTestId('${n.kebab}-search'), 'gra');
    await waitFor(() => {
      expect(screen.getByTestId('item-count')).toHaveTextContent('1');
    });
    expect(router.state.location.search).toEqual({ q: 'gra' });
  });
});
`;
}

export function detailPageTest(n: FeatureNames) {
  return `import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderAt } from '../../../test/app.js';

describe('${n.title}', () => {
  it('opens the details of an item', async () => {
    render((await renderAt('/${n.kebab}')).element);
    await userEvent.click(await screen.findByTestId('${n.item.kebab}-7c9e6679-7425-40de-944b-e07fc1f90ae7'));
    await waitFor(() => {
      expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Ada');
    });
  });
});
`;
}
