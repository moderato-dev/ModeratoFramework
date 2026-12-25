#!/usr/bin/env node
// Release gate (#203): runs a consumer's exact first-run sequence from zero against the PACKED artifacts, before anything is published
// (packages and tags are immutable). No repo lockfiles, no .nuget-local cache, fresh dependency resolution:
// throwaway NuGet folder + local npm registry (Verdaccio, only @moderato-dev/*; the rest is resolved from npmjs), an empty folder,
// `dnx Moderato.Cli new`, then dotnet build, dotnet test, and in the frontend the first run and the checks of the app's own CI (`frontendSteps`).
// Usage: node scripts/release-smoke.mjs <release-folder> <version> [--keep]   (release/nuget/*.nupkg and release/npm/*.tgz)
import { spawn, spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { isolatedDotnetEnv, removeWorkFolder } from './lib/smoke.mjs';
import { consumerChoices, consumerNpmrc, consumerNugetConfig, frontendSteps, stopProcessTree, throwawayNugetConfig, verdaccioConfig } from './lib/release-smoke.mjs';

const [releaseArg, version] = process.argv.slice(2).filter((a) => !a.startsWith('--'));
if (!releaseArg || !version) { console.error('Usage: node scripts/release-smoke.mjs <release-folder> <version> [--keep]'); process.exit(2); }
const release = resolve(releaseArg);
const nugetFeed = join(release, 'nuget').replaceAll('\\', '/');
const npmDir = join(release, 'npm');
const port = 4873;
const registry = `http://127.0.0.1:${port}/`;

const work = mkdtempSync(join(tmpdir(), 'moderato-release-smoke-'));
const app = join(work, 'probe');
mkdirSync(app, { recursive: true });
for (const args of [['init', '-q'], ['-c', 'user.name=smoke', '-c', 'user.email=smoke@example.invalid', 'commit', '-q', '--allow-empty', '-m', 'smoke']]) spawnSync('git', args, { cwd: app, stdio: 'ignore' });
const userNpmrc = join(work, 'npmrc');
writeFileSync(userNpmrc, `//127.0.0.1:${port}/:_authToken=release-smoke\n`);
const env = isolatedDotnetEnv(process.env, {
  NUGET_PACKAGES: join(work, 'nuget-packages'), DOTNET_CLI_HOME: join(work, 'cli-home'), DOTNET_NOLOGO: '1', DOTNET_CLI_TELEMETRY_OPTOUT: '1',
  npm_config_userconfig: userNpmrc, NPM_CONFIG_USERCONFIG: userNpmrc,
});
delete env.MODERATO_PACKAGES_TOKEN;

const step = (text) => console.log(`\n== ${text}`);
function run(command, args, cwd = app) {
  const result = spawnSync(command, args, { cwd, env, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 512 * 1024 * 1024 });
  if (result.status !== 0) throw new Error(`${command} ${args.join(' ')} failed (exit ${result.status})\n${(result.stdout ?? '').slice(-4000)}\n${(result.stderr ?? '').slice(-4000)}`);
  console.log(`   ok: ${command} ${args.join(' ')}`);
}

let registryProcess;
try {
  step('throwaway npm registry (Verdaccio) with the packed @moderato-dev/* tarballs');
  const storage = join(work, 'verdaccio');
  mkdirSync(storage, { recursive: true });
  writeFileSync(join(work, 'verdaccio.yaml'), verdaccioConfig(storage.replaceAll('\\', '/')));
  registryProcess = spawn('npx', ['--yes', 'verdaccio@6.11.5', '--config', join(work, 'verdaccio.yaml'), '--listen', `127.0.0.1:${port}`], { env, stdio: 'ignore', detached: process.platform !== 'win32' });
  for (let i = 0; i < 60; i++) {
    if (spawnSync('curl', ['-fsS', `${registry}-/ping`], { stdio: 'ignore' }).status === 0) break;
    if (i === 59) throw new Error('the throwaway npm registry did not start');
    await new Promise((r) => setTimeout(r, 1000));
  }
  for (const tgz of readdirSync(npmDir).filter((f) => f.endsWith('.tgz'))) run('npm', ['publish', join(npmDir, tgz), '--registry', registry, '--tag', 'smoke'], work);

  step('an empty folder, the packed NuGet folder as the only Moderato source');
  writeFileSync(join(work, 'nuget.config'), throwawayNugetConfig(nugetFeed));
  // The start CLI refuses a development version without its feed: only when this gate runs on local packs.
  const localPacks = version === '0.0.0-dev' ? ['--local-feed', nugetFeed] : [];
  run('dotnet', ['tool', 'exec', `Moderato.Cli@${version}`, '--yes', '--', 'new', 'Probe', '--yes', ...consumerChoices, ...localPacks, '--no-build']);

  step('point the generated app at the throwaway feeds (nothing else changes)');
  const nugetConfig = join(app, 'nuget.config');
  writeFileSync(nugetConfig, consumerNugetConfig(readFileSync(nugetConfig, 'utf8'), nugetFeed));
  const npmrc = join(app, '.npmrc');
  writeFileSync(npmrc, consumerNpmrc(readFileSync(npmrc, 'utf8'), registry));

  step('the first-run sequence of a consumer');
  run('dotnet', ['build']);
  run('dotnet', ['test', '--solution', 'Probe.slnx']);
  for (const step of frontendSteps) run('pnpm', [step]);
  console.log('\nRelease smoke test passed: a fresh app from the packed artifacts builds and tests.');
} catch (error) {
  console.error(`\nRelease smoke test failed: ${error.message}`);
  console.error(`Folder kept for inspection: ${work}`);
  process.exitCode = 1;
} finally {
  if (registryProcess) stopProcessTree(registryProcess);
  spawnSync('dotnet', ['build-server', 'shutdown'], { cwd: work, env, stdio: 'ignore' });
}
if (process.exitCode !== 1) {
  if (process.argv.includes('--keep')) console.log(`Folder: ${work}`);
  else removeWorkFolder(work);
}
