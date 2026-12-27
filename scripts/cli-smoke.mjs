#!/usr/bin/env node
// Gate for the start CLI (#147): packs locally, runs the packed Moderato.Cli the way people do (`dnx` = `dotnet tool exec`),
// non-interactive with an answers file, in a fresh repository (with README.md and an ignore file) in a temp folder outside the repo, and
// checks the result: generated, README kept, .claude/settings.json, CLAUDE.md choices, first build (OpenAPI document, built frontend).
// Usage: node scripts/cli-smoke.mjs [--pack | --no-pack] [--keep]
//   (default)  pack .nuget-local/ and .npm-local/ unless their stamp matches the pack inputs (scripts/lib/pack-inputs.mjs, #128)
//   --pack     always pack
//   --no-pack  reuse the current .nuget-local/ and .npm-local/
//   --keep     keep the temp folder (its path is printed)
// Isolation: DOTNET_CLI_HOME points the template hive (dotnet new install) into the temp folder; NUGET_PACKAGES is pinned to the
// isolated packages folder of the local packs, never the shared global packages folder. MSBuild node reuse is off and the build servers are
// shut down before cleanup, so no process keeps writing into the temp folder; a failed cleanup only warns (#313).
import { execFileSync, spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { repoRoot, toPosix } from './lib/paths.mjs';
import { LOCAL_PACKAGES } from './lib/nuget.mjs';
import { isolatedDotnetEnv, removeWorkFolder } from './lib/smoke.mjs';
import { currentPackInputsHash, readPackStamp, packIsCurrent } from './lib/pack-inputs.mjs';

const root = repoRoot(import.meta.url);
const feed = join(root, '.nuget-local');
const jsFeed = join(root, '.npm-local');
const version = JSON.parse(readFileSync(join(root, 'version.json'), 'utf8')).version;
const work = mkdtempSync(join(tmpdir(), 'moderato-cli-smoke-'));
const app = join(work, 'repo');
// An app lives in a git repository: MinVer (ADR-0046) warns outside one, and CI (CI=true) keeps that warning, an error.
for (const args of [['init', '-q'], ['-c', 'user.name=smoke', '-c', 'user.email=smoke@example.invalid', 'commit', '-q', '--allow-empty', '-m', 'smoke']]) execFileSync('git', args, { cwd: work });
const env = isolatedDotnetEnv(process.env, { NUGET_PACKAGES: join(root, LOCAL_PACKAGES), DOTNET_CLI_HOME: join(work, 'cli-home'), DOTNET_NOLOGO: '1' });

const step = (text) => console.log(`\n== ${text}`);
function check(condition, message) {
  if (!condition) throw new Error(message);
  console.log(`   ok: ${message}`);
}
/** Runs the packed tool through `dotnet tool exec` (what `dnx` runs); returns the exit code and the output. */
function moderato(args) {
  const result = spawnSync('dotnet', ['tool', 'exec', `Moderato.Cli@${version}`, '--add-source', feed, '--yes', '--', ...args],
    { cwd: app, env, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 256 * 1024 * 1024 });
  return { status: result.status, output: `${result.stdout ?? ''}${result.stderr ?? ''}` };
}
const read = (...p) => readFileSync(join(app, ...p), 'utf8');

try {
  if (!process.argv.includes('--no-pack')) {
    const inputs = currentPackInputsHash(root);
    const force = process.argv.includes('--pack');
    for (const [what, script, out] of [['the packages, the templates and the CLI', 'pack-local.mjs', feed], ['the JavaScript packages', 'pack-local-js.mjs', jsFeed]]) {
      if (!force && packIsCurrent(readPackStamp(out), inputs)) { console.log(`\n== ${what}: current pack reused (inputs unchanged; --pack forces)`); continue; }
      step(`pack ${what}`);
      execFileSync(process.execPath, [join(root, 'scripts', script)], { cwd: root, stdio: 'inherit' });
    }
  }

  step('a fresh repository: .git, README.md and an ignore file');
  mkdirSync(join(app, '.git'), { recursive: true });
  writeFileSync(join(app, 'README.md'), '# Ticketing (mine)\n');
  writeFileSync(join(app, '.gitignore'), '.idea/\n');
  writeFileSync(join(work, 'answers.json'), JSON.stringify({
    name: 'Ticketing', description: 'Support tickets for the help desk.', hosting: 'container-apps', auth: 'fake', tenantResolvers: 'path,header', tenantCatalog: 'database', userScope: 'per-tenant', modules: 'Catalog', languages: 'en,de',
    localFeed: toPosix(feed), localJs: toPosix(jsFeed),
  }, null, 2));

  step('moderato schema');
  const schema = moderato(['schema']);
  check(schema.status === 0 && JSON.parse(schema.output).properties.worker, 'the schema ships with the tool');

  step('moderato new without --auth refuses and generates nothing');
  const refused = moderato(['new', 'Ticketing', '--yes', '--no-build']);
  check(refused.status !== 0 && refused.output.includes('auth: required; pass --auth fake|oidc|windows|local|none') && !existsSync(join(app, 'Ticketing.slnx')),
    'without --auth: non-zero exit, the choices listed, nothing generated');

  step(`dnx Moderato.Cli new --from answers.json (Moderato ${version})`);
  const started = performance.now();
  const run = moderato(['new', '--from', join(work, 'answers.json')]);
  if (run.status !== 0) { console.error(run.output); throw new Error(`moderato new failed (exit ${run.status})`); }
  console.log(`   moderato new: ${Math.round((performance.now() - started) / 1000)}s`);

  check(existsSync(join(app, 'Ticketing.slnx')) && !existsSync(join(app, '.moderato-new')), 'generated into the repository root, staging folder gone');
  check(read('README.md') === '# Ticketing (mine)\n', 'the existing README is kept');
  check(read('.gitignore').includes('\n# Kept from the repository\n.idea/\n'), 'the existing ignore lines are kept after the generated ones');
  const settings = JSON.parse(read('.claude', 'settings.json'));
  const source = settings.extraKnownMarketplaces?.moderato?.source ?? {};
  const expectedRef = version === '0.0.0-dev' ? undefined : `v${version}`;
  check(source.source === 'github' && source.repo === 'moderato-dev/ModeratoFramework' && source.ref === expectedRef && settings.enabledPlugins?.['moderato@moderato'] === true,
    `.claude/settings.json: marketplace github, ref ${expectedRef ?? '(none: development version)'}, plugin moderato`);
  const claude = read('CLAUDE.md');
  check(claude.includes('|Hosting|Container Apps; background work in the web host') && claude.includes('|Identity provider · sign-in|Fake OIDC (choose a provider before production) · BFF|')
    && claude.includes('\nSupport tickets for the help desk.\n'), 'CLAUDE.md: choices filled');
  check(claude.includes('|Tenants|tenant module, in the database') && read('src', 'Ticketing.Host', 'Setup', 'SignIn.cs').includes('AddTenantsModule('), 'the tenant module, by the answer tenantCatalog');
  check(claude.includes('|Tickets|<Azure Boards>, key <1234>|'), 'CLAUDE.md: an undecided choice keeps its placeholder');
  check(existsSync(join(app, 'src', 'Catalog', 'Catalog.Module')) && read('Ticketing.slnx').includes('Catalog.Module'), 'the Catalog module is generated and in the solution');
  const moduleLocales = join(app, 'src', 'Catalog', 'Catalog.Domain.Shared', 'locales');
  check(read('languages.json').trim() === '{ "base": "en", "extra": ["de"] }' && existsSync(join(moduleLocales, 'de.json')) && !existsSync(join(moduleLocales, 'nl.json')),
    'languages en,de: languages.json written, the module locale files follow it after the first build');
  const conventions = spawnSync('dotnet', ['test', '--project', join('tests', 'Ticketing.ConventionTests')],
    { cwd: app, env, encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], maxBuffer: 256 * 1024 * 1024 });
  check(conventions.status === 0, `the convention tests pass after the first build (the emulator topology and the locale files are current)${conventions.status === 0 ? '' : `\n${conventions.stdout}${conventions.stderr}`}`);
  check(['Ticketing.Host.json', 'catalog.json'].every((file) => existsSync(join(app, 'src', 'Ticketing.Host', 'openapi', file))), 'first build: the host wrote its OpenAPI documents, combined and per module');
  check(existsSync(join(app, 'src', 'web', 'app', 'dist', 'index.html')), 'first build: the frontend is built');

  step('a second run refuses the now non-empty folder');
  const again = moderato(['new', '--from', join(work, 'answers.json'), '--no-build']);
  check(again.status !== 0 && again.output.includes('is not empty'), 'non-empty folder refused without --force');

  console.log('\nCLI smoke test passed: the packed Moderato.Cli starts an app that builds.');
} catch (error) {
  console.error(`\nCLI smoke test failed: ${error.message}`);
  console.error(`Folder kept for inspection: ${work}`);
  process.exitCode = 1;
} finally {
  // The build servers (Roslyn, Razor) started with this env would outlive the run.
  spawnSync('dotnet', ['build-server', 'shutdown'], { cwd: work, env, stdio: 'ignore' });
}
if (process.exitCode !== 1) {
  if (process.argv.includes('--keep')) console.log(`Folder: ${work}`);
  else removeWorkFolder(work);
}
