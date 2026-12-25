import type { FeatureNames } from '../names.js';

export function queriesModule(n: FeatureNames, apiModule: string) {
  return `import type { ListQuery } from '@moderato-dev/shell';
import { get${n.item.pascal}Query, list${n.pascal}Query } from '${apiModule}';

/** The list page's query: the URL state as the operation's parameters. Query and mutation options come from the app's API client. */
export const list${n.pascal} = ({ page, pageSize, q }: ListQuery) => list${n.pascal}Query({ Search: q, Page: page, PageSize: pageSize });

export const get${n.item.pascal} = get${n.item.pascal}Query;
`;
}

export function i18nModule(n: FeatureNames, languages: readonly string[]) {
  const loaders = languages
    .map(
      (l) =>
        `  ${/^[a-z]+$/.test(l) ? l : `'${l}'`}: () => import('./locales/${l}.json', { with: { type: 'json' } }),`,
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

export function routesModule(n: FeatureNames) {
  return `import { lazyPage, listDefaults, listSearch, rootRoute } from '@moderato-dev/shell';
import { createRoute, stripSearchParams } from '@tanstack/react-router';
import { get${n.item.pascal}, list${n.pascal} } from './queries.js';

// Sortable once the API sorts: \`listSearch(['Name'], { sort: 'Name' })\`.
const ${n.camel}Search = listSearch();

/** Lazy pages: each page is its own chunk, loaded on navigation (and preloaded on hover). */
export const ${n.camel}ListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '${n.kebab}',
  validateSearch: ${n.camel}Search,
  search: { middlewares: [stripSearchParams(listDefaults(${n.camel}Search))] },
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.query({ ...list${n.pascal}(deps), staleTime: 'static' }),
  component: lazyPage(() => import('./pages/${n.pascal}ListPage/${n.pascal}ListPage.js'), '${n.pascal}ListPage'),
});

export const ${n.camel}DetailRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '${n.kebab}/$id',
  loader: ({ context, params }) => context.queryClient.query({ ...get${n.item.pascal}(params.id), staleTime: 'static' }),
  component: lazyPage(() => import('./pages/${n.pascal}DetailPage/${n.pascal}DetailPage.js'), '${n.pascal}DetailPage'),
});
`;
}

export function indexModule(n: FeatureNames, permission: string) {
  return `import { defineFeature } from '@moderato-dev/shell';
import { ${n.camel}DetailRoute, ${n.camel}ListRoute } from './routes.js';

export { ${n.camel}Messages } from './i18n.js';

/** Mount in the app: \`rootRoute.addChildren(routesOf([${n.camel}Feature, …]))\`. */
export const ${n.camel}Feature = defineFeature({
  id: '${n.kebab}',
  routes: [${n.camel}ListRoute, ${n.camel}DetailRoute],
  navigation: [{ label: '${n.title}', labelKey: 'title', namespace: '${n.kebab}', to: '/${n.kebab}', permission: '${permission}' }],
});
`;
}
