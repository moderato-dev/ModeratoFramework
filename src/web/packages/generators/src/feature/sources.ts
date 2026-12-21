import type { FeatureNames } from '../names.js';

export function apiModule(n: FeatureNames) {
  return `import { queryScope } from '@moderato-dev/api';
import type { ${n.pascal}Search } from '../search.js';
import { list${n.pascal} as list${n.pascal}Request } from './generated/index.js';

/** Query keys start with '${n.kebab}': invalidate \`${n.camel}Queries.all()\` after a change. */
export const ${n.camel}Queries = queryScope('${n.kebab}');

export const list${n.pascal} = ({ page, pageSize }: ${n.pascal}Search) =>
  ${n.camel}Queries.queryOptions('list', (init) => list${n.pascal}Request({ Page: page, PageSize: pageSize }, init), [page, pageSize]);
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

export function routesModule(n: FeatureNames) {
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
  component: lazyRouteComponent(() => import('./pages/${n.pascal}ListPage/${n.pascal}ListPage.js'), '${n.pascal}ListPage'),
});
`;
}

export function indexModule(n: FeatureNames, permission: string) {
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
