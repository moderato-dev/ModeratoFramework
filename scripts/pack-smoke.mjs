#!/usr/bin/env node
// Gate: packs everything locally, then restores and builds tests/PackSmoke, a consumer of the packed Moderato.Sdk.
// Usage: node scripts/pack-smoke.mjs [--no-pack]   (--no-pack: reuse the current .nuget-local/)
import { execFileSync } from 'node:child_process';
import { rmSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { staleSmokeOutputs, LOCAL_PACKAGES } from './lib/nuget.mjs';

const root = repoRoot(import.meta.url);
const smoke = join(root, 'tests', 'PackSmoke');
// The consumer's nuget.config sets the isolated packages folder; NUGET_PACKAGES would override it, so it is pinned to the same folder.
const consumer = { ...process.env, NUGET_PACKAGES: join(root, LOCAL_PACKAGES) };
const run = (cmd, args, cwd, env = process.env) => execFileSync(cmd, args, { cwd, env, stdio: 'inherit' });

try {
  if (!process.argv.includes('--no-pack')) run(process.execPath, [join(root, 'scripts', 'pack-local.mjs')], root);
  // Lock files and assets of the previous run pin the content hash of the previous pack.
  for (const rel of staleSmokeOutputs(walk(smoke))) rmSync(join(smoke, rel), { recursive: true, force: true });
  // cwd = tests/PackSmoke, so its global.json (msbuild-sdks) and nuget.config (local feed) apply.
  // Not locked: the lock file was just deleted (CI sets ContinuousIntegrationBuild, which turns locked mode on).
  run('dotnet', ['restore', '-p:RestoreLockedMode=false', '-nologo'], smoke, consumer);
  run('dotnet', ['build', '--no-restore', '-nologo'], smoke, consumer);
  console.log('Pack smoke test passed: the packed Moderato.Sdk and packages build a consumer.');
} catch {
  console.error('Pack smoke test failed (see output above).');
  process.exit(1);
}
