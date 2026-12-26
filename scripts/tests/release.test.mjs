import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import {
  DEV_VERSION, parseVersion, bumpLevel, nextVersion, releaseFromTag, floatingAliases, npmPublishTag, sliceChangelog, committedVersionProblem, releaseRefProblem, lastReleaseTag,
  releaseBase, reachableReleases, releaseRange, withMarketplaceRef,
} from '../lib/release.mjs';

// ADR-0038 / #106: version from the commits, immutable tags, floating aliases; the pipeline alone makes a version.
describe('parseVersion accepts only release and preview versions', () => {
  test('a release tag', () => assert.deepEqual(parseVersion('v1.4.2'), { major: 1, minor: 4, patch: 2, preview: null }));
  test('a preview tag', () => assert.deepEqual(parseVersion('v2.0.0-preview.3'), { major: 2, minor: 0, patch: 0, preview: 3 }));
  test('a version without the v prefix', () => assert.equal(parseVersion('0.1.0').minor, 1));
  test('rejects other suffixes, leading zeros and the dev placeholder', () => {
    for (const text of ['v1.2', 'v1.2.3-rc.1', 'v01.2.3', 'v1.2.3-preview', DEV_VERSION, 'latest']) assert.equal(parseVersion(text), null, text);
  });
  test('rejects a preview of a patch (previews are X.Y.0-preview.N)', () => assert.equal(parseVersion('v1.2.3-preview.1'), null));
});

describe('bumpLevel reads the Conventional Commits merged since the last release', () => {
  test('a feat: makes a minor', () => assert.equal(bumpLevel(['fix(results): x', 'feat(jobs): y']), 'minor'));
  test('only fixes, performance or docs make a patch', () => assert.equal(bumpLevel(['fix: a', 'perf: b', 'docs(skills): c']), 'patch'));
  test('a ! or a BREAKING CHANGE footer makes a major', () => {
    assert.equal(bumpLevel(['feat(results)!: drop Ensure']), 'major');
    assert.equal(bumpLevel(['fix: x\n\nBREAKING CHANGE: renamed']), 'major');
  });
  test('chores, CI, tests and merge commits release nothing', () =>
    assert.equal(bumpLevel(['chore: a', 'ci: b', 'test: c', 'Merge pull request #1 from x']), null));
});

describe('nextVersion computes the version a dispatched release gets', () => {
  const tags = ['v1.3.0', 'v1.3.1', 'v1.4.0-preview.1', 'v1.4.0-preview.2'];
  test('the first release starts from 0.0.0', () => assert.equal(nextVersion({ tags: [], messages: ['feat: a'], channel: 'release' }), '0.1.0'));
  test('a fix after the last release is a patch', () => assert.equal(nextVersion({ tags, messages: ['fix: a'], channel: 'release' }), '1.3.2'));
  test('a feat is a minor, regardless of earlier previews', () => assert.equal(nextVersion({ tags, messages: ['feat: a'], channel: 'release' }), '1.4.0'));
  test('a breaking change is a major from 1.0 on', () => assert.equal(nextVersion({ tags, messages: ['feat!: a'], channel: 'release' }), '2.0.0'));
  test('a breaking change before 1.0 is a minor (SemVer 0.x)', () =>
    assert.equal(nextVersion({ tags: ['v0.3.1'], messages: ['feat!: a'], channel: 'release' }), '0.4.0'));
  test('a preview continues the numbering of its X.Y.0', () => assert.equal(nextVersion({ tags, messages: ['feat: a'], channel: 'preview' }), '1.4.0-preview.3'));
  test('a preview after only fixes still previews the next minor', () => assert.equal(nextVersion({ tags, messages: ['fix: a'], channel: 'preview' }), '1.4.0-preview.3'));
  test('the numbers of the previews from before the public repository are never used again', () =>
    assert.equal(nextVersion({ tags: [], messages: ['feat: a'], channel: 'preview' }), '0.1.0-preview.10'));
  test('a preview of the next major starts at preview.1', () => assert.equal(nextVersion({ tags, messages: ['feat!: a'], channel: 'preview' }), '2.0.0-preview.1'));
  test('refuses when nothing releasable merged', () =>
    assert.throws(() => nextVersion({ tags, messages: ['chore: a'], channel: 'release' }), /Nothing to release since v1\.3\.1/));
  test('a breaking commit on release/N.x fails instead of computing N+1.0.0', () =>
    assert.throws(() => nextVersion({ tags, messages: ['fix!: a'], channel: 'release', branch: 'release/1.x' }), /breaking commit on release\/1\.x/));
  test('fixes on release/N.x are a patch of N', () =>
    assert.equal(nextVersion({ tags, messages: ['fix: a'], channel: 'release', branch: 'release/1.x' }), '1.3.2'));
  test('ignores tags that are not versions', () => assert.equal(nextVersion({ tags: ['v1.0.0', 'nightly', 'v9'], messages: ['fix: a'], channel: 'release' }), '1.0.1'));
});

describe('releaseFromTag validates a release tag and refuses to republish', () => {
  test('a new version tag', () => assert.deepEqual(releaseFromTag('v1.4.0', { released: [] }), { version: '1.4.0', tag: 'v1.4.0', prerelease: false }));
  test('a preview tag is a prerelease', () => assert.equal(releaseFromTag('v2.0.0-preview.1', { released: [] }).prerelease, true));
  test('refuses a tag that is not a version', () => assert.throws(() => releaseFromTag('v1.4', { released: [] }), /not a release tag/));
  test('refuses a version that already has a release (immutable)', () =>
    assert.throws(() => releaseFromTag('v1.4.0', { released: ['v1.4.0'] }), /already released/));
});

describe('floatingAliases moves npm dist-tags and image tags to the newest version they stand for', () => {
  const tags = ['v1.3.0', 'v1.4.0', 'v2.0.0', 'v2.1.0', 'v2.2.0-preview.1'];
  test('a release of the current major moves latest, latest-N, N.Y and N', () =>
    assert.deepEqual(floatingAliases('2.1.1', tags), { npm: ['latest', 'latest-2'], image: ['2.1.1', '2.1', '2', 'latest'] }));
  test('a patch of the previous major moves only its own aliases (npm latest-1, image 1.4 and 1)', () =>
    assert.deepEqual(floatingAliases('1.4.1', tags), { npm: ['latest-1'], image: ['1.4.1', '1.4', '1'] }));
  test('a patch of an older minor keeps N on the newer minor', () =>
    assert.deepEqual(floatingAliases('1.3.1', tags), { npm: [], image: ['1.3.1', '1.3'] }));
  test('a preview moves next and edge', () =>
    assert.deepEqual(floatingAliases('2.2.0-preview.2', tags), { npm: ['next'], image: ['2.2.0-preview.2', 'edge'] }));
  test('an older preview moves nothing', () =>
    assert.deepEqual(floatingAliases('2.2.0-preview.1', [...tags, 'v2.3.0-preview.1']), { npm: [], image: ['2.2.0-preview.1'] }));
  test('npm dist-tags are never SemVer ranges (npm refuses v1, so the previous major is latest-1)', () =>
    assert.ok(floatingAliases('1.4.1', tags).npm.every((t) => !/^v?\d/.test(t))));
});

describe('npmPublishTag names the dist-tag a version is published under', () => {
  test('the first alias it moves', () => assert.equal(npmPublishTag('2.1.1', ['latest', 'latest-2']), 'latest'));
  test('without an alias a tag of its own, so npm never moves latest by default', () => assert.equal(npmPublishTag('1.3.1', []), 'latest-1.3'));
});

describe('sliceChangelog takes the notes of one version out of the git-cliff output', () => {
  const changelog = '# Changelog\n\n## 1.4.0 · 2026-12-20\n\n### Features\n- **jobs**: Retry (#12)\n\n## 1.3.1 · 2026-12-13\n\n### Fixes\n- Old\n';
  test('only the section of that version, without its heading', () => assert.equal(sliceChangelog(changelog, '1.4.0'), '### Features\n- **jobs**: Retry (#12)\n'));
  test('the last section runs to the end', () => assert.equal(sliceChangelog(changelog, '1.3.1'), '### Fixes\n- Old\n'));
  test('a version without changes says so', () => assert.equal(sliceChangelog(changelog, '9.9.9'), 'No changes.\n'));
});

describe('committedVersionProblem keeps real versions out of the repository', () => {
  test('the dev placeholder is fine', () => assert.equal(committedVersionProblem(DEV_VERSION), null));
  test('a real version is refused: only the release workflow stamps one', () => assert.match(committedVersionProblem('1.2.0'), /release workflow/));
});

describe('releaseRefProblem allows releases from main and release/N.x only', () => {
  test('a release or a preview from main', () => {
    assert.equal(releaseRefProblem(['main'], 'release'), null);
    assert.equal(releaseRefProblem(['main'], 'preview'), null);
  });
  test('a release from the previous major\'s branch', () => assert.equal(releaseRefProblem(['release/1.x'], 'release'), null));
  test('no previews from a release branch', () => assert.match(releaseRefProblem(['release/1.x'], 'preview'), /main only/));
  test('no release from a feature branch', () => assert.match(releaseRefProblem(['feature/framework-build-out'], 'release'), /main or release\/N\.x/));
});

describe('lastReleaseTag finds where the commits of the next release start', () => {
  test('the newest release tag, previews skipped', () => assert.equal(lastReleaseTag(['v1.2.0', 'v1.10.0', 'v1.11.0-preview.1', 'x']), 'v1.10.0'));
  test('none before the first release', () => assert.equal(lastReleaseTag(['v0.1.0-preview.1']), null));
});

// The stamped tag sits on a detached child of the released commit, so `git tag --merged` never lists it (#106).
describe('a release tag counts as merged through the commit it released', () => {
  const ancestors = (...refs) => (ref) => refs.includes(ref);
  test('a stamped tag: its parent is an ancestor, the range starts there', () => assert.equal(releaseBase('v1.0.0', ancestors('v1.0.0^1')), 'v1.0.0^1'));
  test('a tag on the branch itself: the tag is the base', () => assert.equal(releaseBase('v1.0.0', ancestors('v1.0.0', 'v1.0.0^1')), 'v1.0.0'));
  test('a tag off this branch is not reachable', () => assert.equal(releaseBase('v1.0.0', ancestors()), null));
  test('reachableReleases keeps only reachable tags with their base', () =>
    assert.deepEqual(reachableReleases(['v1.0.0', 'v1.1.0', 'x'], ancestors('v1.0.0^1')), [{ tag: 'v1.0.0', base: 'v1.0.0^1' }]));
  test('the next version counts from the stamped tag', () => {
    const reachable = reachableReleases(['v1.0.0'], ancestors('v1.0.0^1')).map((r) => r.tag);
    assert.equal(nextVersion({ tags: reachable, messages: ['fix: x'], channel: 'release' }), '1.0.1');
  });
  test('the release notes range runs from the previous release base to the tag', () =>
    assert.equal(releaseRange('v1.1.0', ['v1.0.0', 'v1.1.0'], ancestors('v1.0.0^1')), 'v1.0.0^1..v1.1.0'));
  test('the first release has no range: git-cliff takes the whole history', () => assert.equal(releaseRange('v0.1.0', ['v0.1.0'], ancestors()), ''));
});


describe('withMarketplaceRef (#141): the app template pins the marketplace to the release tag', () => {
  const settings = () => ({ extraKnownMarketplaces: { moderato: { source: { source: 'github', repo: 'moderato-dev/ModeratoFramework' } } } });
  const sourceOf = (s) => s.extraKnownMarketplaces.moderato.source;
  test('a release version sets ref to its v-tag', () => {
    const s = settings();
    withMarketplaceRef(s, '1.2.3');
    assert.equal(sourceOf(s).ref, 'v1.2.3');
  });
  test('the dev placeholder removes the ref (follows the default branch)', () => {
    const s = settings();
    sourceOf(s).ref = 'v1.2.3';
    withMarketplaceRef(s, DEV_VERSION);
    assert.equal('ref' in sourceOf(s), false);
  });
  test('settings without the moderato marketplace come back unchanged', () => {
    const s = { enabledPlugins: { 'moderato@moderato': true } };
    assert.deepEqual(withMarketplaceRef(structuredClone(s), '1.2.3'), s);
  });
});
