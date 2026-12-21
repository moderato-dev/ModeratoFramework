import { kebabOf, type FeatureNames } from '../names.js';

export function listPage(n: FeatureNames) {
  return `import { useTranslation } from '@moderato-dev/i18n';
import { PageHeader, Pagination, Stack, Table, Text, EmptyState, type TableColumn } from '@moderato-dev/ui-contracts';
import { useRouteSearch } from '@moderato-dev/shell';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { list${n.pascal} } from '../../queries.js';
import { ${n.camel}ListRoute as route } from '../../routes.js';

interface Item {
  id: string;
  name: string;
}

export function ${n.pascal}ListPage() {
  const { t } = useTranslation('${n.kebab}');
  const search = useRouteSearch(route);
  const navigate = useNavigate();
  const { data, isPending } = useQuery({ ...list${n.pascal}(search), placeholderData: keepPreviousData });
  const columns: TableColumn<Item>[] = [
    { id: 'name', header: t('column.name'), isRowHeader: true, cell: (item) => item.name },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('title')} description={t('description')} />
      {data ? <Text tone="muted" testId="item-count">{t('count', { count: data.totalItems })}</Text> : null}
      <Table
        caption={t('title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(item) => item.id}
        isLoading={isPending}
        emptyState={<EmptyState title={t('empty.title')} />}
      />
      {data && (data.totalPages ?? 0) > 1 ? (
        <Pagination
          page={data.page}
          pageSize={data.pageSize}
          totalItems={data.totalItems}
          totalPages={data.totalPages ?? 0}
          onPageChange={(page) => void navigate({ to: route.fullPath, search: { ...search, page } })}
        />
      ) : null}
    </Stack>
  );
}
`;
}

export function pageTest(n: FeatureNames, module: string) {
  return `import { defaultPageSize } from '@moderato-dev/api';
import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ${n.camel}Feature, ${n.camel}Messages } from '../../index.js';

const items = [
  { id: '7c9e6679-7425-40de-944b-e07fc1f90ae7', name: 'Ada' },
  { id: '9b2e1c55-0d6f-4a8e-b0a4-2f3c1d9e8a10', name: 'Grace' },
];

/** A fake backend: the list as the host serves it. */
function backend(request: Request): Promise<Response> {
  const url = new URL(request.url);
  if (url.pathname === '/api/${kebabOf(module)}/${n.kebab}') {
    return Promise.resolve(Response.json({ items, page: 1, pageSize: defaultPageSize, totalItems: items.length, totalPages: 1 }));
  }
  return Promise.resolve(Response.json({ status: 404, title: 'Not Found' }, { status: 404 }));
}

async function renderAt(path: string) {
  const i18n = await createI18n({ language: 'en', namespaces: [${n.camel}Messages] });
  return testApp({ features: [${n.camel}Feature], components: tailwindComponents, fetch: backend, path, i18n, user: { permissions: ['${n.kebab}.read'] } });
}

describe('${n.title}', () => {
  it('lists the items with their count', async () => {
    render((await renderAt('/${n.kebab}')).element);
    expect(await screen.findByRole('heading', { level: 1, name: '${n.title}' })).toBeInTheDocument();
    expect(await screen.findByTestId('item-count')).toHaveTextContent('2');
    expect(screen.getByRole('rowheader', { name: 'Grace' })).toBeInTheDocument();
  });
});
`;
}
