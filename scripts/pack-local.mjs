#!/usr/bin/env node
// Packs every packable project of Moderato.slnx (incl. Moderato.Sdk) into <repo>/.nuget-local/ and clears the caches
// that would otherwise keep serving an older pack: the version stays the same (version.json), the content does not.
// Usage: node scripts/pack-local.mjs
import { execFileSync } from 'node:child_process';
import { rmSync, mkdirSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { globalPackagesFolder, moderatoCacheEntries } from './lib/nuget.mjs';

const root = repoRoot(import.meta.url);
const feed = join(root, '.nuget-local');
const dotnet = (...args) => execFileSync('dotnet', args, { cwd: root, stdio: 'inherit' });
const dotnetOut = (...args) => execFileSync('dotnet', args, { cwd: root, encoding: 'utf8' });

// 1. Fresh feed with only this pack.
rmSync(feed, { recursive: true, force: true });
mkdirSync(feed, { recursive: true });
dotnet('pack', 'Moderato.slnx', '-c', 'Release', '-o', feed, '-nologo');

// 2. MSBuild nodes and build servers keep resolved SDKs (the NuGet SDK resolver caches per process) and loaded analyzers.
dotnet('build-server', 'shutdown');

// 3. Restores and the SDK resolver extract into the global packages folder; same version = never re-extracted.
const packages = globalPackagesFolder(dotnetOut('nuget', 'locals', 'global-packages', '--list'));
const stale = existsSync(packages) ? moderatoCacheEntries(readdirSync(packages)) : [];
for (const name of stale) rmSync(join(packages, name), { recursive: true, force: true });

const packed = readdirSync(feed).filter((f) => f.endsWith('.nupkg'));
console.log(`Packed ${packed.length} packages into ${feed}; removed ${stale.length} cached Moderato packages from ${packages}.`);
