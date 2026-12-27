#!/usr/bin/env node
// Keeps every Moderato version equal to version.json. Committed, that is the dev placeholder 0.0.0-dev; only the release
// workflow stamps a real version, at pack time and never committed (ADR-0038, #106).
// Usage: node scripts/sync-version.mjs [--check | --set <X.Y.Z[-preview.N]>]
//   --check: report mismatches and a real version in version.json, exit 1, change nothing
//   --set:   write the version into version.json and every part (release workflow)
import { readFileSync, writeFileSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { jsManifests, withManifestVersion } from './lib/jspackages.mjs';
import { sameIgnoringEol, matchEol, normalizeEol } from './lib/frontmatter.mjs';
import { parseVersion, committedVersionProblem, withMarketplaceRef } from './lib/release.mjs';

const root = repoRoot(import.meta.url);
const check = process.argv.includes('--check');
const setAt = process.argv.indexOf('--set');
const mismatches = [];

if (setAt > 0) {
  const stamp = process.argv[setAt + 1] ?? '';
  if (!parseVersion(stamp) || stamp.startsWith('v')) {
    console.error(`${stamp || '(none)'} is not a release version (X.Y.Z or X.Y.0-preview.N).`);
    process.exit(1);
  }
  writeFileSync(join(root, 'version.json'), JSON.stringify({ version: stamp }, null, 2) + '\n');
}
const { version } = JSON.parse(readFileSync(join(root, 'version.json'), 'utf8'));

function update(file, transform) {
  const path = join(root, file);
  if (!existsSync(path)) return;
  const before = readFileSync(path, 'utf8');
  const after = transform(normalizeEol(before));
  if (sameIgnoringEol(after, before)) return;
  mismatches.push(file);
  if (!check) writeFileSync(path, matchEol(after, before));
}

const json = (fn) => (text) => {
  const data = JSON.parse(text);
  fn(data);
  return JSON.stringify(data, null, 2) + '\n';
};

update('.claude-plugin/marketplace.json', json((m) => m.plugins.forEach((p) => (p.version = version))));

for (const plugin of readdirSync(join(root, 'claude/plugins'))) {
  update(`claude/plugins/${plugin}/.claude-plugin/plugin.json`, json((p) => {
    p.version = version;
    (p.dependencies ?? []).forEach((d) => typeof d === 'object' && (d.version = `=${version}`));
  }));
}

for (const manifest of jsManifests(root)) update(manifest, (text) => withManifestVersion(text, version));

update('templates/project/global.json', json((g) => (g['msbuild-sdks']['Moderato.Sdk'] = version)));
update('templates/app/.template.config/template.json', json((t) => (t.symbols.moderatoVersion.defaultValue = version)));
update('templates/app/.claude/settings.json', json((s) => withMarketplaceRef(s, version)));
update('templates/project/.claude/settings.json', json((s) => withMarketplaceRef(s, version)));
update('tests/PackSmoke/global.json', json((g) => (g['msbuild-sdks']['Moderato.Sdk'] = version)));
update('.devcontainer/Dockerfile', (t) => t.replace(/^(FROM ghcr\.io\/moderato-dev\/moderato-devcontainer:).*$/m, `$1${version}`));
update('src/dotnet/Directory.Build.props', (t) => t.replace(/<ModeratoVersion>[^<]*<\/ModeratoVersion>/, `<ModeratoVersion>${version}</ModeratoVersion>`));
update('src/dotnet/Tooling/Moderato.Sdk/Sdk/Sdk.props', (t) => t.replace(/(<ModeratoVersion Condition="[^"]*">)[^<]*(<\/ModeratoVersion>)/, `$1${version}$2`));

const committed = check ? committedVersionProblem(version) : null;
if (committed) {
  console.error(committed);
  process.exit(1);
}
if (mismatches.length === 0) console.log(`All parts at ${version}.`);
else if (check) {
  console.error(`Not at ${version}:\n- ${mismatches.join('\n- ')}\nRun: node scripts/sync-version.mjs`);
  process.exit(1);
} else console.log(`Updated to ${version}:\n- ${mismatches.join('\n- ')}`);
