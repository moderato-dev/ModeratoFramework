#!/usr/bin/env node
// Keeps every Moderato version equal to version.json.
// Usage: node scripts/sync-version.mjs [--check]   (--check: report mismatches, exit 1, change nothing)
import { readFileSync, writeFileSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { jsManifests, withManifestVersion } from './lib/jspackages.mjs';
import { sameIgnoringEol, matchEol, normalizeEol } from './lib/frontmatter.mjs';

const root = repoRoot(import.meta.url);
const check = process.argv.includes('--check');
const { version } = JSON.parse(readFileSync(join(root, 'version.json'), 'utf8'));
const mismatches = [];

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
update('tests/PackSmoke/global.json', json((g) => (g['msbuild-sdks']['Moderato.Sdk'] = version)));
update('.devcontainer/Dockerfile', (t) => t.replace(/^(FROM ghcr\.io\/moderato-dev\/moderato-devcontainer:).*$/m, `$1${version}`));
update('src/dotnet/Directory.Build.props', (t) => t.replace(/<ModeratoVersion>[^<]*<\/ModeratoVersion>/, `<ModeratoVersion>${version}</ModeratoVersion>`));
update('src/dotnet/Moderato.Sdk/Sdk/Sdk.props', (t) => t.replace(/(<ModeratoVersion Condition="[^"]*">)[^<]*(<\/ModeratoVersion>)/, `$1${version}$2`));

if (mismatches.length === 0) console.log(`All parts at ${version}.`);
else if (check) {
  console.error(`Not at ${version}:\n- ${mismatches.join('\n- ')}\nRun: node scripts/sync-version.mjs`);
  process.exit(1);
} else console.log(`Updated to ${version}:\n- ${mismatches.join('\n- ')}`);
