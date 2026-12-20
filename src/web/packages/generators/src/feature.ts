import { featureNames, type FeatureNames } from './names.js';

export interface FeatureOptions {
  /** Feature name in kebab-case (`customer-notes`); a `features-` prefix is dropped. */
  name: string;
  /** npm scope of the app's packages (`@acme`). */
  scope: string;
  /** The backend module the feature belongs to, PascalCase (`Catalog`): the host tags each operation with it, so the client filters on it. */
  module: string;
  /** The app's name in PascalCase (`Acme`): its API client generates from `../../<App>.Host/openapi/<App>.Host.json` (from `src/web-features/<kebab>/`). */
  app: string;
  /** Version range of the `@moderato-dev/*` packages: the framework version, or `workspace:*` inside the framework. */
  moderatoVersion: string;
  /** Permission that guards the feature's navigation entry; default `<name>.read`. */
  permission?: string;
  /**
   * Languages of the feature's locale files, base first: the app's `languages.json` (base + extra). Default `['en', 'nl']`.
   * A language without starter translations starts as a copy of the base language's, to be translated.
   */
  languages?: readonly string[];
}

export interface FeatureTemplate {
  /** Package directory name (`customer-notes`): the feature lives in `src/web-features/customer-notes/`. */
  directory: string;
  packageName: string;
  namespace: string;
  /** Relative path → content. The generated API client and `messages.gen.ts` are added by `renderFeature`. */
  files: Record<string, string>;
  /** Stand-in for the module's operations in the host document, only so the new feature compiles and tests at once; never written. */
  starterOpenApi: string;
  /** Tag of the module's operations in the host document. */
  tag: string;
  baseLocalePath: string;
}

const json = (value: unknown) => `${JSON.stringify(value, null, 2)}\n`;

/** Pinned like the rest of the workspace (save-exact): bump with the framework. */
const toolVersions = {
  '@tanstack/react-form': '1.33.6',
  '@tanstack/react-query': '5.108.7',
  '@tanstack/react-router': '1.171.0',
  '@testing-library/jest-dom': '8.0.0',
  '@testing-library/react': '16.3.3',
  '@testing-library/dom': '10.4.2',
  '@testing-library/user-event': '14.6.15',
  '@types/react': '19.3.3',
  '@types/react-dom': '19.3.0',
  eslint: '9.39.5',
  jsdom: '31.1.0',
  orval: '8.54.0',
  react: '19.3.1',
  'react-dom': '19.3.1',
  typescript: '6.0.3',
  vitest: '5.1.2',
} as const;

/** The host's OpenAPI document, written by the .NET host build (ADR-0048: filtered per module with `--tags` until #85). */
export const hostDocument = (o: Pick<FeatureOptions, 'app'>) => `../../${o.app}.Host/openapi/${o.app}.Host.json`;

function packageJson(n: FeatureNames, o: FeatureOptions) {
  const m = o.moderatoVersion;
  return json({
    name: `${o.scope}/features-${n.kebab}`,
    version: '0.1.0',
    private: true,
    type: 'module',
    sideEffects: false,
    exports: { '.': { types: './dist/index.d.ts', default: './dist/index.js' } },
    files: ['dist'],
    scripts: {
      generate: `moderato-api generate --input ${hostDocument(o)} --tags ${o.module} --output src/api/generated && moderato-i18n generate`,
      build: `moderato-api check --input ${hostDocument(o)} --tags ${o.module} --output src/api/generated && moderato-i18n check && tsc -p tsconfig.build.json`,
      typecheck: 'tsc -p tsconfig.json',
      lint: 'eslint . && moderato-i18n validate --sources src',
      test: 'vitest run',
    },
    dependencies: {},
    peerDependencies: {
      '@moderato-dev/api': m,
      '@moderato-dev/i18n': m,
      '@moderato-dev/shell': m,
      '@moderato-dev/ui-contracts': m,
      '@tanstack/react-form': '^1.33.0',
      '@tanstack/react-query': '^5.108.0',
      '@tanstack/react-router': '^1.171.0',
      react: '^19.0.0',
    },
    devDependencies: {
      '@moderato-dev/api': m,
      '@moderato-dev/eslint-config': m,
      '@moderato-dev/i18n': m,
      '@moderato-dev/shell': m,
      '@moderato-dev/tsconfig': m,
      '@moderato-dev/ui-contracts': m,
      '@moderato-dev/ui-tailwind': m,
      ...toolVersions,
    },
  });
}

const tsconfig = json({
  extends: '@moderato-dev/tsconfig/library.json',
  compilerOptions: { noEmit: true, rootDir: '.', types: ['@testing-library/jest-dom/vitest'] },
  include: ['src', 'test', '*.ts'],
});

const tsconfigBuild = json({
  extends: '@moderato-dev/tsconfig/library.json',
  compilerOptions: { rootDir: 'src', outDir: 'dist' },
  include: ['src'],
  exclude: ['src/**/*.test.tsx'],
});

const eslintConfig = `import { moderato } from '@moderato-dev/eslint-config';

export default moderato({ tsconfigRootDir: import.meta.dirname, role: 'feature' });
`;

const vitestConfig = `import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: { environment: 'jsdom', setupFiles: ['./test/setup.ts'], css: false },
});
`;

const testSetup = `import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { afterEach } from 'vitest';

configure({ asyncUtilTimeout: 4000 });   // the first lazy route of a run can take longer than the default second on a loaded machine
afterEach(cleanup);

// jsdom has no <dialog> methods: the Dialog contract calls them.
HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
  this.setAttribute('open', '');
};
HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
  this.removeAttribute('open');
};
`;

const int = (format: string) => ({ type: 'integer', format });

/** `CustomerNotes` → `customer-notes`: the module's URL segment. */
const kebabOf = (pascal: string) => pascal.replace(/(?<=[a-z0-9])(?=[A-Z])/g, '-').toLowerCase();

/** What `dotnet new moderato-feature --kind query` emits: the list operation only, as the host serves it. */
function openApi(n: FeatureNames, module: string) {
  const item = `${n.pascal}Item`;
  const ref = (name: string) => ({ $ref: `#/components/schemas/${name}` });
  return json({
    openapi: '3.2.0',
    info: {
      title: `${n.title} API`,
      version: '1.0.0',
      description: "Stand-in for the module's operations in the host document.",
    },
    paths: {
      [`/api/${kebabOf(module)}/${n.kebab}`]: {
        get: {
          operationId: `List${n.pascal}`,
          tags: [module],
          parameters: [
            { name: 'Page', in: 'query', schema: { ...int('int32'), default: 1 } },
            { name: 'PageSize', in: 'query', schema: { ...int('int32'), default: 25 } },
          ],
          responses: {
            '200': {
              description: 'OK',
              content: { 'application/json': { schema: ref(`PagedResultOf${item}`) } },
            },
            '400': {
              description: 'Bad Request',
              content: { 'application/problem+json': { schema: ref('HttpValidationProblemDetails') } },
            },
          },
        },
      },
    },
    components: {
      schemas: {
        [item]: {
          type: 'object',
          required: ['id', 'name'],
          properties: { id: { type: 'string', format: 'uuid' }, name: { type: 'string' } },
        },
        [`PagedResultOf${item}`]: {
          type: 'object',
          required: ['items', 'page', 'pageSize', 'totalItems'],
          properties: {
            items: { type: 'array', items: ref(item) },
            page: int('int32'),
            pageSize: int('int32'),
            totalItems: int('int64'),
            totalPages: { ...int('int32'), readOnly: true },
          },
        },
        HttpValidationProblemDetails: {
          type: 'object',
          properties: {
            type: { type: ['string', 'null'] },
            title: { type: ['string', 'null'] },
            status: { type: ['integer', 'null'], format: 'int32' },
            detail: { type: ['string', 'null'] },
            errors: { type: 'object', additionalProperties: { type: 'array', items: { type: 'string' } } },
          },
        },
      },
    },
  });
}

function locales(n: FeatureNames): Record<string, Record<string, string>> {
  const en = {
    title: n.title,
    '@title': 'Page title and navigation label.',
    description: `All ${n.title.toLowerCase()} you have access to.`,
    'column.name': 'Name',
    count: '{count, plural, =0 {No items} one {# item} other {# items}}',
    '@count': 'Number of results; count is the total over all pages.',
    'empty.title': 'Nothing here yet',
  };
  return {
    en,
    nl: {
      title: n.title,
      description: `Alle ${n.title.toLowerCase()} waartoe je toegang hebt.`,
      'column.name': 'Naam',
      count: '{count, plural, =0 {Geen items} one {# item} other {# items}}',
      'empty.title': 'Nog niets hier',
    },
    fr: {
      title: n.title,
      description: `Tous les ${n.title.toLowerCase()} auxquels vous avez accès.`,
      'column.name': 'Nom',
      count: '{count, plural, =0 {Aucun élément} one {# élément} other {# éléments}}',
      'empty.title': 'Rien pour l’instant',
    },
    de: {
      title: n.title,
      description: `Alle ${n.title.toLowerCase()}, auf die Sie Zugriff haben.`,
      'column.name': 'Name',
      count: '{count, plural, =0 {Keine Einträge} one {# Eintrag} other {# Einträge}}',
      'empty.title': 'Noch nichts vorhanden',
    },
  };
}

function apiModule(n: FeatureNames) {
  return `import { queryScope } from '@moderato-dev/api';
import type { ${n.pascal}Search } from '../search.js';
import { list${n.pascal} as list${n.pascal}Request } from './generated/index.js';

/** Query keys start with '${n.kebab}': invalidate \`${n.camel}Queries.all()\` after a change. */
export const ${n.camel}Queries = queryScope('${n.kebab}');

export const list${n.pascal} = ({ page, pageSize }: ${n.pascal}Search) =>
  ${n.camel}Queries.queryOptions('list', (init) => list${n.pascal}Request({ Page: page, PageSize: pageSize }, init), [page, pageSize]);
`;
}

function searchModule(n: FeatureNames) {
  return `import { defineSearch, listSearch, type SearchOf } from '@moderato-dev/shell';

/** The list page's URL state: \`?page=2&q=ada&sort=name\`. */
export const ${n.camel}SearchSchema = listSearch(['name'], { sort: 'name' });
export const validate${n.pascal}Search = defineSearch(${n.camel}SearchSchema);
export type ${n.pascal}Search = SearchOf<typeof ${n.camel}SearchSchema>;
`;
}

function i18nModule(n: FeatureNames, languages: readonly string[]) {
  const loaders = languages
    .map(
      (l) => `  ${/^[a-z]+$/.test(l) ? l : `'${l}'`}: () => import('./locales/${l}.json', { with: { type: 'json' } }),`,
    )
    .join('\n');
  return `import { defineNamespace } from '@moderato-dev/i18n';
import './locales/messages.gen.js';

/** Register in the app: \`createI18n({ namespaces: [${n.camel}Messages, …] })\`. */
export const ${n.camel}Messages = defineNamespace('${n.kebab}', {
${loaders}
});
`;
}

function listPage(n: FeatureNames) {
  return `import { useTranslation } from '@moderato-dev/i18n';
import { PageHeader, Pagination, Stack, Table, Text, EmptyState, type TableColumn } from '@moderato-dev/ui-contracts';
import { useRouteSearch } from '@moderato-dev/shell';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { list${n.pascal} } from '../api/index.js';
import { ${n.camel}ListRoute as route } from '../routes.js';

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
      {data ? <Text tone="muted">{t('count', { count: data.totalItems })}</Text> : null}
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

function routesModule(n: FeatureNames) {
  return `import { rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent } from '@tanstack/react-router';
import { list${n.pascal} } from './api/index.js';
import { validate${n.pascal}Search } from './search.js';

/** Lazy pages: each page is its own chunk, loaded on navigation (and preloaded on hover). */
export const ${n.camel}ListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '${n.kebab}',
  validateSearch: validate${n.pascal}Search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.query({ ...list${n.pascal}(deps), staleTime: 'static' }),
  component: lazyRouteComponent(() => import('./pages/${n.pascal}ListPage.js'), '${n.pascal}ListPage'),
});
`;
}

function indexModule(n: FeatureNames, permission: string) {
  return `import { defineFeature } from '@moderato-dev/shell';
import { ${n.camel}ListRoute } from './routes.js';

export { ${n.camel}Messages } from './i18n.js';
export { ${n.camel}Queries } from './api/index.js';

/** Mount in the app: \`rootRoute.addChildren(routesOf([${n.camel}Feature, …]))\`. */
export const ${n.camel}Feature = defineFeature({
  id: '${n.kebab}',
  routes: [${n.camel}ListRoute],
  navigation: [{ label: '${n.title}', labelKey: 'title', namespace: '${n.kebab}', to: '/${n.kebab}', permission: '${permission}' }],
});
`;
}

function pageTest(n: FeatureNames, module: string) {
  return `import { createI18n } from '@moderato-dev/i18n';
import { testApp } from '@moderato-dev/shell/testing';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ${n.camel}Feature, ${n.camel}Messages } from '../src/index.js';

const items = [
  { id: '7c9e6679-7425-40de-944b-e07fc1f90ae7', name: 'Ada' },
  { id: '9b2e1c55-0d6f-4a8e-b0a4-2f3c1d9e8a10', name: 'Grace' },
];

/** A fake backend: the list as the host serves it. */
function backend(request: Request): Promise<Response> {
  const url = new URL(request.url);
  if (url.pathname === '/api/${kebabOf(module)}/${n.kebab}') {
    return Promise.resolve(Response.json({ items, page: 1, pageSize: 25, totalItems: items.length, totalPages: 1 }));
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
    expect(await screen.findByText('2 items')).toBeInTheDocument();
    expect(screen.getByText('Grace')).toBeInTheDocument();
  });
});
`;
}

/** The files of a new feature package, without the generated sources. */
export function featureTemplate(options: FeatureOptions): FeatureTemplate {
  const n = featureNames(options.name);
  const permission = options.permission ?? `${n.kebab}.read`;
  const languages = options.languages ?? ['en', 'nl'];
  const available = locales(n);
  const base = languages[0] ?? 'en';
  const starter = (language: string) => available[language] ?? available[base] ?? available.en ?? {};
  const localeFiles = Object.fromEntries(
    languages.map((language) => [`src/locales/${language}.json`, json(starter(language))]),
  );
  return {
    directory: n.kebab,
    packageName: `${options.scope}/features-${n.kebab}`,
    namespace: n.kebab,
    starterOpenApi: openApi(n, options.module),
    tag: options.module,
    baseLocalePath: `src/locales/${base}.json`,
    files: {
      'package.json': packageJson(n, options),
      'tsconfig.json': tsconfig,
      'tsconfig.build.json': tsconfigBuild,
      'eslint.config.js': eslintConfig,
      'vitest.config.ts': vitestConfig,
      'test/setup.ts': testSetup,
      ...localeFiles,
      'src/api/index.ts': apiModule(n),
      'src/search.ts': searchModule(n),
      'src/i18n.ts': i18nModule(n, languages),
      [`src/pages/${n.pascal}ListPage.tsx`]: listPage(n),
      'src/routes.ts': routesModule(n),
      'src/index.ts': indexModule(n, permission),
      [`test/${n.pascal}.test.tsx`]: pageTest(n, options.module),
    },
  };
}
