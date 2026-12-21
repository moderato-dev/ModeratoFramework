import type { FeatureNames } from '../names.js';

export function queriesModule(n: FeatureNames, apiModule: string) {
  return `import { list${n.pascal}Query } from '${apiModule}';
import type { ${n.pascal}Search } from './search.js';

/** The list page's query: the URL state as the operation's parameters. Query and mutation options come from the app's API client. */
export const list${n.pascal} = ({ page, pageSize }: ${n.pascal}Search) => list${n.pascal}Query({ Page: page, PageSize: pageSize });
`;
}

export function searchModule(n: FeatureNames) {
  return `import { defineSearch, listSearch, type SearchOf } from '@moderato-dev/shell';

/** The list page's URL state: \`?page=2&q=ada&sort=name\`. */
export const ${n.camel}SearchSchema = listSearch(['name'], { sort: 'name' });
export const validate${n.pascal}Search = defineSearch(${n.camel}SearchSchema);
export type ${n.pascal}Search = SearchOf<typeof ${n.camel}SearchSchema>;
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
  return `import { rootRoute } from '@moderato-dev/shell';
import { createRoute, lazyRouteComponent } from '@tanstack/react-router';
import { list${n.pascal} } from './queries.js';
import { validate${n.pascal}Search } from './search.js';

/** Lazy pages: each page is its own chunk, loaded on navigation (and preloaded on hover). */
export const ${n.camel}ListRoute = createRoute({
  getParentRoute: () => rootRoute,
  path: '${n.kebab}',
  validateSearch: validate${n.pascal}Search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.query({ ...list${n.pascal}(deps), staleTime: 'static' }),
  component: lazyRouteComponent(() => import('./pages/${n.pascal}ListPage/${n.pascal}ListPage.js'), '${n.pascal}ListPage'),
});
`;
}

export function indexModule(n: FeatureNames, permission: string) {
  return `import { defineFeature } from '@moderato-dev/shell';
import { ${n.camel}ListRoute } from './routes.js';

export { ${n.camel}Messages } from './i18n.js';

/** Mount in the app: \`rootRoute.addChildren(routesOf([${n.camel}Feature, …]))\`. */
export const ${n.camel}Feature = defineFeature({
  id: '${n.kebab}',
  routes: [${n.camel}ListRoute],
  navigation: [{ label: '${n.title}', labelKey: 'title', namespace: '${n.kebab}', to: '/${n.kebab}', permission: '${permission}' }],
});
`;
}
