// The public documentation site (ADR-0016): pure checks of scripts/docs-site.mjs and its tests.

/** GitHub Pages refuses a site above 1 GB. */
export const MAX_SITE_BYTES = 1_000_000_000;

/** Rows that cannot be published: a path in another form than `/a/b/`, or used twice. */
export function sectionProblems(sections) {
  const paths = sections.map(({ path }) => path);
  return [
    ...paths.filter((path) => !/^\/(?:[a-z0-9.-]+\/)*$/.test(path)).map((path) => `${path}: write it in lower case, with a slash at both ends`),
    ...new Set(paths.filter((path, at) => paths.indexOf(path) !== at).map((path) => `${path}: two sections on one path`)),
  ];
}

const isHiddenFromSearch = (html) =>
  [...html.replace(/<!--[\s\S]*?-->/g, '').matchAll(/<meta\b[^>]*>/gi)].some(([tag]) => /\bname=["']robots["']/i.test(tag) && /\bcontent=["'][^"']*\bnoindex\b/i.test(tag));

/** What keeps the built site from being published. `pages`: `{ file, html }` of every HTML file; `bytes`: the size of the whole site. */
export const siteProblems = ({ pages, bytes }) => [
  ...(pages.length === 0 ? ['the site has no pages'] : []),
  ...pages.filter(({ html }) => !isHiddenFromSearch(html)).map(({ file }) => `${file}: no <meta name="robots" content="noindex, nofollow">`),
  ...(bytes > MAX_SITE_BYTES ? [`the site is ${Math.round(bytes / 1e6)} MB; GitHub Pages takes 1 GB`] : []),
];

export const withVersion = (html, version) => html.replaceAll('{{version}}', version);
