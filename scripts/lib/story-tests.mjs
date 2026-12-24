// Every story runs in the browser checks (ADR-0060): pure helpers of scripts/story-tests.mjs and its tests.

const BASE_CONTRACTS = '@moderato-dev/ui-contracts';

/** Packages with stories that no `test:stories` run renders, or that lie where CI does not look (scripts/lib/ci-changes.mjs). */
export function storyGaps(packages) {
  const runners = packages.filter(({ scripts }) => scripts['test:stories']);
  const rendered = (name) => runners.some(({ storybook }) =>
    storybook.includes(`${name}/components`) || (name === BASE_CONTRACTS && /contractStories\((?![^)]*components:)/.test(storybook)));
  return packages.filter(({ stories }) => stories > 0).flatMap(({ folder, name, scripts }) => [
    ...(folder.startsWith('ui-') || folder === 'account' ? [] : [`${name} has stories outside src/web/packages/ui-*: CI does not check them`]),
    ...(scripts['test:stories'] || rendered(name) ? [] : [`${name} has stories that no Storybook with a "test:stories" script renders`]),
  ]);
}

/** The approved image next to which `…/test-results/stories/<scheme>/<story>-actual.png` failed. */
export const imagePath = (actual) => actual.replace('test-results/stories/', 'screenshots/').replace(/-actual\.png$/, '.png');
