#!/usr/bin/env node
// Packs every @moderato-dev/* package into <repo>/.npm-local/ (pnpm pack: workspace:* ranges become the version), the JavaScript
// counterpart of pack-local.mjs. `dotnet new moderato-app --local-js <that folder>` makes the generated app resolve @moderato-dev/*
// from these tarballs (pnpm.overrides); packages are not published.
// Usage: node scripts/pack-local-js.mjs [--no-build]
import { execFileSync } from 'node:child_process';
import { mkdirSync, readFileSync, readdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from './lib/paths.mjs';
import { moderatoPackages, tarballName } from './lib/jspackages.mjs';
import { currentPackInputsHash, writePackStamp } from './lib/pack-inputs.mjs';

const root = repoRoot(import.meta.url);
const out = join(root, '.npm-local');
// pnpm is a .cmd shim on Windows.
const pnpm = (args, cwd) => execFileSync(process.platform === 'win32' ? 'pnpm.cmd' : 'pnpm', args, { cwd, stdio: 'inherit', shell: process.platform === 'win32' });

// The stamp (hash of the inputs before packing) lets template-smoke reuse this pack (#128).
const build = !process.argv.includes('--no-build');
const inputs = currentPackInputsHash(root);
if (build) pnpm(['exec', 'turbo', 'run', 'build', '--filter=@moderato-dev/*'], root);

rmSync(out, { recursive: true, force: true });
mkdirSync(out, { recursive: true });
const packages = moderatoPackages(root, (manifest) => JSON.parse(readFileSync(join(root, manifest), 'utf8')));
for (const { dir } of packages) pnpm(['pack', '--pack-destination', out], join(root, dir));

const packed = new Set(readdirSync(out));
const missing = packages.filter(({ name, version }) => !packed.has(tarballName(name, version)));
if (missing.length > 0) throw new Error(`Not packed: ${missing.map((p) => p.name).join(', ')}`);
// --no-build packs an existing dist/ (ignored by git, so the hash cannot vouch for it): no stamp.
if (build) writePackStamp(out, inputs);
console.log(`Packed ${packages.length} packages into ${out}.`);
