// Release versions (ADR-0038, #106): only the release workflow makes a version, from a tag `vX.Y.Z` or `vX.Y.0-preview.N`.
// Committed files carry DEV_VERSION; the workflow stamps the release version at pack time (sync-version --set).

/** The version every committed file carries; local packs use it too. */
export const DEV_VERSION = '0.0.0-dev';

const VERSION = /^v?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-preview\.([1-9]\d*))?$/;

/** `{ major, minor, patch, preview }` (preview: number or null), or null when the text is not a release or preview version. */
export function parseVersion(text) {
  const m = VERSION.exec(text);
  if (!m) return null;
  const [major, minor, patch] = m.slice(1, 4).map(Number);
  const preview = m[4] ? Number(m[4]) : null;
  if (preview !== null && patch !== 0) return null;
  return { major, minor, patch, preview };
}

const format = ({ major, minor, patch, preview }) => `${major}.${minor}.${patch}${preview === null ? '' : `-preview.${preview}`}`;

/** SemVer order; a preview sorts before its release. */
function compare(a, b) {
  for (const key of ['major', 'minor', 'patch']) if (a[key] !== b[key]) return a[key] - b[key];
  if (a.preview === b.preview) return 0;
  if (a.preview === null) return 1;
  if (b.preview === null) return -1;
  return a.preview - b.preview;
}

const versions = (tags) => tags.map(parseVersion).filter(Boolean);
const newest = (list) => list.reduce((best, v) => (best && compare(best, v) >= 0 ? best : v), null);

/** 'major' | 'minor' | 'patch' | null from commit messages (Conventional Commits; squash merge = PR title, ADR-0015). */
export function bumpLevel(messages) {
  let level = null;
  for (const message of messages) {
    const m = /^(\w+)(?:\([^)]*\))?(!)?:/.exec(message);
    if (!m) continue;
    if (m[2] || /^BREAKING[ -]CHANGE:/m.test(message)) return 'major';
    if (m[1] === 'feat') level = 'minor';
    else if (['fix', 'perf', 'docs'].includes(m[1])) level ??= 'patch';
  }
  return level;
}

function bump(v, level) {
  // SemVer 0.x: a breaking change bumps the minor.
  if (level === 'major' && v.major === 0) level = 'minor';
  if (level === 'major') return { major: v.major + 1, minor: 0, patch: 0, preview: null };
  if (level === 'minor') return { major: v.major, minor: v.minor + 1, patch: 0, preview: null };
  return { ...v, patch: v.patch + 1, preview: null };
}

// Previews 1 to 9 were immutable releases of before the repository went public. GitHub never accepts those tag names again, also when they are deleted (ADR-0038).
const LAST_PRIVATE_PREVIEW = 'v0.1.0-preview.9';

/**
 * The version a dispatched release gets. `tags`: the tags merged into the branch being released; `messages`: the commits
 * since its newest release tag; `branch`: the dispatched branch (a breaking commit on release/N.x is an error); channel 'release' (X.Y.Z) or 'preview' (X.Y.0-preview.N, from main).
 */
export function nextVersion({ tags, messages, channel, branch = 'main' }) {
  const all = versions([...tags, LAST_PRIVATE_PREVIEW]);
  const last = newest(all.filter((v) => v.preview === null)) ?? { major: 0, minor: 0, patch: 0, preview: null };
  const level = bumpLevel(messages);
  if (!level) throw new Error(`Nothing to release since v${format(last)}: no feat, fix, perf, docs or breaking commit.`);
  if (level === 'major' && /^release\/\d+\.x$/.test(branch))
    throw new Error(`A breaking commit on ${branch} would start a new major; ${branch} takes fixes only. Fix or revert it (ADR-0038).`);
  if (channel !== 'preview') return format(bump(last, level));
  const base = bump(last, level === 'patch' ? 'minor' : level);
  const previews = all.filter((v) => v.preview !== null && compare({ ...v, preview: null }, base) === 0).map((v) => v.preview);
  return format({ ...base, preview: Math.max(0, ...previews) + 1 });
}

/** The tag of the newest release (previews skipped), or null before the first release. */
export function lastReleaseTag(tags) {
  const last = newest(versions(tags).filter((v) => v.preview === null));
  return last ? `v${format(last)}` : null;
}

/**
 * Where the commits after a release start. A stamped tag sits on a detached child of the released commit, so `<tag>^1` is the
 * released commit; a tag on the branch itself (not made by the workflow) is its own base. Null when the tag is not reachable.
 * `isAncestor(ref)`: whether the ref is an ancestor of the branch (`git merge-base --is-ancestor`).
 */
export function releaseBase(tag, isAncestor) {
  if (isAncestor(tag)) return tag;
  return isAncestor(`${tag}^1`) ? `${tag}^1` : null;
}

/** The release tags (previews too) reachable from the branch, each with its base ref. */
export function reachableReleases(tags, isAncestor) {
  return tags.filter(parseVersion).flatMap((tag) => {
    const base = releaseBase(tag, isAncestor);
    return base ? [{ tag, base }] : [];
  });
}

/** The git range of one release's notes: from the newest previous release (previews skipped) to the tag; empty for the first (no range: the whole history). */
export function releaseRange(tag, allTags, isAncestor) {
  const previous = reachableReleases(allTags.filter((t) => t !== tag), isAncestor);
  const last = lastReleaseTag(previous.map((r) => r.tag));
  return last ? `${previous.find((r) => r.tag === last).base}..${tag}` : '';
}

/** Validates a release tag; refuses a version that already has a GitHub release (versions are immutable). */
export function releaseFromTag(tag, { released }) {
  const v = parseVersion(tag);
  if (!v || !tag.startsWith('v')) throw new Error(`${tag} is not a release tag (vX.Y.Z or vX.Y.0-preview.N).`);
  if (released.includes(tag)) throw new Error(`${tag} is already released; versions are immutable, release a new one.`);
  return { version: format(v), tag, prerelease: v.preview !== null };
}

/**
 * The floating aliases a version moves, given all existing tags: npm dist-tags (`latest`, `latest-N`, `next`) and image tags
 * (`X.Y.Z`, `X.Y`, `X`, `latest`, `edge`). An alias moves only when no newer version holds it.
 * npm refuses dist-tags that are SemVer ranges, so the newest release of major N is `latest-N`, not `vN`.
 */
export function floatingAliases(version, tags) {
  const v = parseVersion(version);
  const all = [...versions(tags), v];
  const isNewest = (list) => compare(newest(list), v) === 0;
  const npm = [];
  const image = [version];
  if (v.preview !== null) {
    if (isNewest(all.filter((o) => o.preview !== null))) npm.push('next'), image.push('edge');
    return { npm, image };
  }
  const releases = all.filter((o) => o.preview === null);
  const ofMajor = releases.filter((o) => o.major === v.major);
  const overall = isNewest(releases);
  if (overall) npm.push('latest');
  if (isNewest(ofMajor)) npm.push(`latest-${v.major}`);
  if (isNewest(ofMajor.filter((o) => o.minor === v.minor))) image.push(`${v.major}.${v.minor}`);
  if (isNewest(ofMajor)) image.push(`${v.major}`);
  if (overall) image.push('latest');
  return { npm, image };
}

/** The dist-tag to publish under: npm moves `latest` by default, so a version without aliases gets one of its own. */
export function npmPublishTag(version, npmAliases) {
  const v = parseVersion(version);
  return npmAliases[0] ?? `latest-${v.major}.${v.minor}`;
}

/** The notes of one version from git-cliff output (cliff.toml headings `## X.Y.Z · date`), without its heading. */
export function sliceChangelog(markdown, version) {
  const lines = markdown.replace(/\r\n/g, '\n').split('\n');
  const start = lines.findIndex((l) => l.startsWith(`## ${version} `) || l === `## ${version}`);
  if (start < 0) return 'No changes.\n';
  let end = lines.findIndex((l, i) => i > start && l.startsWith('## '));
  if (end < 0) end = lines.length;
  const body = lines.slice(start + 1, end).join('\n').trim();
  return body ? `${body}\n` : 'No changes.\n';
}

/** Null when version.json carries the dev placeholder; otherwise why a real version must not be committed. */
export function committedVersionProblem(version) {
  if (version === DEV_VERSION) return null;
  return `version.json says ${version}: committed files carry ${DEV_VERSION}; only the release workflow stamps a real version (ADR-0038).`;
}

/**
 * Null when a release may be made from these branches (the dispatched branch);
 * otherwise why not. Releases come from main or release/N.x; previews from main only (ADR-0038).
 */
export function releaseRefProblem(branches, channel) {
  if (branches.includes('main')) return null;
  const releaseBranch = branches.find((b) => /^release\/\d+\.x$/.test(b));
  if (releaseBranch && channel === 'preview') return `Previews come from main only, not ${releaseBranch} (ADR-0038).`;
  if (releaseBranch) return null;
  return `Releases come from main or release/N.x, not ${branches.join(', ') || 'an unknown branch'} (ADR-0038).`;
}

/** Pins (or, for the dev placeholder, unpins) the Moderato marketplace in an app's .claude/settings.json to the release tag (#141). */
export function withMarketplaceRef(settings, version) {
  const source = settings.extraKnownMarketplaces?.moderato?.source;
  if (!source) return settings;
  if (version === DEV_VERSION) delete source.ref;
  else source.ref = `v${version}`;
  return settings;
}
