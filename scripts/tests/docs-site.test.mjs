import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, globSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { sections } from '../../docs-site/sections.mjs';
import { MAX_SITE_BYTES, sectionProblems, siteProblems, withVersion } from '../lib/docs-site.mjs';
import { normalizeEol } from '../lib/frontmatter.mjs';
import { repoRoot } from '../lib/paths.mjs';

const root = join(repoRoot(import.meta.url), '..');
const read = (file) => normalizeEol(readFileSync(join(root, file), 'utf8'));
const jobOf = (workflow, id) => workflow.split(/^ {2}(?=[\w-]+:$)/m).find((text) => text.startsWith(`${id}:`)) ?? '';

const noindex = '<meta name="robots" content="noindex, nofollow">';
const page = { file: 'index.html', html: `<head>${noindex}</head>` };

describe('the sections of the site', () => {
  test('each has its own path', () => assert.deepEqual(sectionProblems(sections), []));
  test('two on one path are refused', () =>
    assert.deepEqual(sectionProblems([{ path: '/a/' }, { path: '/a/' }, { path: '/a/' }]), ['/a/: two sections on one path']));
  test('a path without its slashes is refused, so it cannot hide a double one', () => assert.equal(sectionProblems([{ path: '/a' }, { path: 'a/' }]).length, 2));
});

describe('the built site is refused', () => {
  test('not when every page is hidden from search engines', () => assert.deepEqual(siteProblems({ pages: [page], bytes: 1 }), []));
  test('when a page misses noindex, or has it in a comment only', () => {
    for (const html of ['<head></head>', `<!-- ${noindex} -->`, '<meta name="robots" content="index">', '<meta name="description" content="noindex">'])
      assert.match(siteProblems({ pages: [page, { file: 'a/b.html', html }], bytes: 1 }).join(), /^a\/b\.html: /, html);
  });
  test('when it is empty or above the limit of GitHub Pages', () =>
    assert.equal(siteProblems({ pages: [], bytes: MAX_SITE_BYTES + 1 }).length, 2));
});

describe('the home page', () => {
  const home = read('docs-site/home/index.html');
  test('shows the version of the build', () => assert.match(withVersion(home, '1.2.3'), /Preview 1\.2\.3: things still change/));
  test('links to sections of the site, relative, so it works under any address', () => {
    const own = [...home.matchAll(/<a href="([^"]+)"/g)].map(([, href]) => href).filter((href) => !href.startsWith('https://'));
    assert.ok(own.length > 0);
    for (const href of own) assert.ok(sections.some(({ path }) => path === `/${href}`), href);
  });
  test('links to a licence that exists', () => {
    assert.match(home, /blob\/main\/LICENSE"/);
    assert.ok(existsSync(join(root, 'LICENSE')));
  });
});

describe('docs-site.yml', () => {
  const workflow = read('.github/workflows/docs-site.yml');
  test('builds the tag it gets, called by a release or by hand', () => {
    assert.match(workflow, /^ {2}workflow_call:\n {4}inputs:\n {6}tag:/m);
    assert.match(workflow, /^ {2}workflow_dispatch:\n {4}inputs:\n {6}tag:/m);
    assert.match(jobOf(workflow, 'build'), /ref: refs\/tags\/\$\{\{ inputs\.tag \}\}/);
    assert.match(jobOf(workflow, 'build'), /run: node scripts\/docs-site\.mjs$/m);
  });
  test('only the deploy job may write', () => {
    assert.match(workflow, /^permissions:\n {2}contents: read\n\n/m);
    assert.equal(workflow.match(/: write/g).length, 2);
    assert.match(jobOf(workflow, 'deploy'), /permissions:\n {6}pages: write\n {6}id-token: write/);
  });
  test('gives the same site for the same tag: actions on a commit, exact Node, fixed runner, no cache, no secrets', () => {
    const uses = [...workflow.matchAll(/uses: (.+)/g)].map(([, action]) => action);
    assert.ok(uses.length > 0);
    for (const action of uses) assert.match(action, /@[0-9a-f]{40} # v\d+\.\d+\.\d+/);
    assert.match(workflow, /node-version: \d+\.\d+\.\d+$/m);
    assert.doesNotMatch(workflow, /-latest|secrets\.|cache: pnpm|actions\/cache/);
  });
});

test('a release publishes the site of its own tag after the packages, not from release/N.x, and no job waits for it', () => {
  const release = read('.github/workflows/release.yml');
  const job = jobOf(release, 'docs-site');
  assert.match(job, /needs: \[plan, publish\]/);
  assert.match(job, /if: .*!startsWith\(github\.ref_name, 'release\/'\)/);
  assert.match(job, /uses: \.\/\.github\/workflows\/docs-site\.yml\n {4}with:\n {6}tag: \$\{\{ needs\.plan\.outputs\.tag \}\}/);
  assert.doesNotMatch(release, /needs: .*docs-site/);
});

test('a pull request builds the site and does not publish it', () => {
  const ci = read('.github/workflows/ci.yml');
  assert.match(jobOf(ci, 'stories'), /run: node scripts\/docs-site\.mjs$/m);
  assert.doesNotMatch(ci, /deploy-pages|docs-site\.yml/);
});

test('the published Storybook tells nobody about its use or its machine', () => {
  const main = read('src/web/packages/storybook-tailwind/.storybook/main.ts');
  assert.match(main, /disableTelemetry: true, disableProjectJson: true/);
  for (const head of ['manager-head.html', 'preview-head.html']) assert.match(read(`src/web/packages/storybook-tailwind/.storybook/${head}`), /noindex, nofollow/);
});

test('the published Storybook binds the components it shows: moderatoUi reads no devDependencies', () => {
  const { dependencies } = JSON.parse(read('src/web/packages/storybook-tailwind/package.json'));
  const main = read('src/web/packages/storybook-tailwind/.storybook/main.ts');
  const shown = [...main.matchAll(/@moderato-dev\/ui-(?!contracts\/(?:storybook|vite))[a-z-]+/g)].map(([name]) => name);
  assert.ok(shown.length > 0);
  for (const name of ['@moderato-dev/ui-contracts', ...shown]) assert.ok(dependencies[name], name);
});

test('every Storybook imports its stylesheet itself: a production build drops the import in the index of a package (#517)', () => {
  const previews = globSync('src/web/packages/*/.storybook/preview.tsx', { cwd: root });
  assert.ok(previews.length > 1);
  for (const file of previews) assert.match(read(file), /^import '[^']+\.css';$/m, file);
});
