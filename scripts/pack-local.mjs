#!/usr/bin/env node
// Packs every packable project of Moderato.slnx (incl. Moderato.Sdk) into <repo>/.nuget-local/. Its consumers (tests/PackSmoke,
// samples/Ticketing, apps generated with --local-feed) extract packages into <repo>/.nuget-local-packages/ (globalPackagesFolder in
// their nuget.config), never into the shared global packages folder: the version stays the same (version.json), the content does not.
// This script clears the Moderato packages from that isolated folder and seeds it with hard links from the global packages folder,
// so restores don't download third-party packages again. It never changes the global packages folder.
// Usage: node scripts/pack-local.mjs
import { execFileSync } from 'node:child_process';
import { rmSync, mkdirSync, readdirSync, existsSync, statSync, linkSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { globalPackagesFolder, moderatoCacheEntries, packagesToSeed, LOCAL_PACKAGES } from './lib/nuget.mjs';
import { currentPackInputsHash, writePackStamp } from './lib/pack-inputs.mjs';

const root = repoRoot(import.meta.url);
const feed = join(root, '.nuget-local');
const packages = join(root, LOCAL_PACKAGES);
const dotnet = (...args) => execFileSync('dotnet', args, { cwd: root, stdio: 'inherit' });
const dotnetOut = (...args) => execFileSync('dotnet', args, { cwd: root, encoding: 'utf8' });

// 1. Fresh feed with only this pack; the stamp (hash of the inputs before packing, written last so a failed clear or seed
// leaves no stamp) lets template-smoke reuse it (#128).
const inputs = currentPackInputsHash(root);
rmSync(feed, { recursive: true, force: true });
mkdirSync(feed, { recursive: true });
dotnet('pack', 'Moderato.slnx', '-c', 'Release', '-o', feed, '-nologo');

// 2. MSBuild nodes and build servers keep resolved SDKs (the NuGet SDK resolver caches per process) and loaded analyzers.
dotnet('build-server', 'shutdown');

// 3. Restores and the SDK resolver extract into the packages folder; same version = never re-extracted.
mkdirSync(packages, { recursive: true });
const stale = moderatoCacheEntries(readdirSync(packages));
for (const name of stale) rmSync(join(packages, name), { recursive: true, force: true });

// 4. Seed: hard links cost no disk space; NuGet never changes an extracted package in place.
// Only extracted package versions count (an interrupted seed is completed on the next run).
const versions = (folder) => readdirSync(folder).filter((id) => statSync(join(folder, id)).isDirectory())
  .flatMap((id) => readdirSync(join(folder, id)).map((version) => `${id}/${version}`))
  .filter((p) => existsSync(join(folder, p, '.nupkg.metadata')));
// .nupkg.metadata last: it marks a package folder as extracted.
const last = (entry) => (entry.name === '.nupkg.metadata' ? 1 : 0);
const linkTree = (from, to) => {
  mkdirSync(to, { recursive: true });
  for (const entry of readdirSync(from, { withFileTypes: true }).sort((a, b) => last(a) - last(b))) {
    if (entry.isDirectory()) linkTree(join(from, entry.name), join(to, entry.name));
    else if (!existsSync(join(to, entry.name))) linkSync(join(from, entry.name), join(to, entry.name));
  }
};
const global = globalPackagesFolder(dotnetOut('nuget', 'locals', 'global-packages', '--list'));
let seeded = 0;
if (existsSync(global)) {
  try {
    for (const p of packagesToSeed(versions(global), versions(packages))) {
      linkTree(join(global, p), join(packages, p));
      seeded++;
    }
  } catch (error) {
    // EXDEV: the global packages folder is on another file system (devcontainer volume, another Windows drive). Copying every
    // package is slower than the downloads, so the seed is skipped.
    if (error.code === 'EXDEV') console.log(`${global} is on another file system: no seed, restores download into ${packages}.`);
    else console.warn(`Seeding ${packages} stopped (${error.code ?? error.message}): restores download the rest.`);
  }
}

// NUGET_PACKAGES overrides globalPackagesFolder of every nuget.config (the smoke scripts set it to the isolated folder themselves).
if (process.env.NUGET_PACKAGES) console.warn(`NUGET_PACKAGES is set: restores outside the smoke scripts use ${process.env.NUGET_PACKAGES}, not ${packages}. Unset it.`);

writePackStamp(feed, inputs);
const packed = readdirSync(feed).filter((f) => f.endsWith('.nupkg'));
console.log(`Packed ${packed.length} packages into ${feed}; removed ${stale.length} Moderato packages from ${packages}, seeded ${seeded} package versions from ${global}.`);
