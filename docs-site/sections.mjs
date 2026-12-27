// The public site, one row per part. Paths: ADR-0016; `node scripts/docs-site.mjs` builds them all.
// `path`: under the root of the site; `output`: the folder that is copied there; `command`: makes that folder, if it is not in git.
export const sections = [
  { path: '/', output: 'docs-site/home' },
  {
    path: '/storybook/tailwind/',
    command: 'pnpm exec turbo run storybook:build --filter=@moderato-dev/storybook-tailwind',
    output: 'src/web/packages/storybook-tailwind/storybook-static',
  },
];
