#!/usr/bin/env node
// Slow gate for the dotnet new templates: packs everything locally, installs Moderato.Templates into an isolated template hive,
// generates app -> module -> features in a temp folder OUTSIDE the repo (no parent Directory.Build.props leaks in), applies the
// manual wiring the templates print, and builds and tests the result against the packed packages.
// Usage: node scripts/template-smoke.mjs [--no-pack] [--keep]
//   --no-pack  reuse the current .nuget-local/
//   --keep     keep the generated folder (its path is printed)
// Slow (integration) tests of the generated module run when MODERATO_TEST_SQL is set or a Docker daemon answers.
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, rmSync, readFileSync, writeFileSync, readdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { repoRoot, toPosix } from './lib/paths.mjs';
import { wireModuleIntoHost, wireFeatureIntoModule, addTranslation, addHttpClientSetting, kebab } from './lib/templates.mjs';

const root = repoRoot(import.meta.url);
const feed = join(root, '.nuget-local');
const keep = process.argv.includes('--keep');
const work = mkdtempSync(join(tmpdir(), 'moderato-template-smoke-'));
const hive = join(work, 'hive');
const app = join(work, 'Ticketing');
mkdirSync(hive);

const APP = 'Ticketing';
const MODULE = 'Catalog';
const INTEGRATION = 'Sanctions';
const features = [
  { name: 'AddProduct', aggregate: 'Product', area: 'Products', kind: 'command' },
  { name: 'ListProducts', aggregate: 'Product', area: 'Products', kind: 'query' },
];

const step = (text) => console.log(`\n== ${text}`);
function run(cmd, args, { cwd = work, expectFailure = false } = {}) {
  const result = spawnSync(cmd, args, { cwd, encoding: 'utf8', maxBuffer: 256 * 1024 * 1024 });
  const output = `${result.stdout ?? ''}${result.stderr ?? ''}`;
  const failed = result.status !== 0;
  if (failed !== expectFailure) {
    console.error(output);
    throw new Error(`${cmd} ${args.join(' ')} ${expectFailure ? 'should have failed' : `failed (exit ${result.status})`}`);
  }
  return output;
}
const dotnetNew = (args, cwd) => run('dotnet', ['new', ...args, '--debug:custom-hive', hive], { cwd });
const read = (...p) => readFileSync(join(app, ...p), 'utf8');
const write = (p, text) => writeFileSync(join(app, ...p), text);
const lockFree = ['-p:RestoreLockedMode=false', '-nologo'];   // no lock files yet; CI would otherwise restore locked

function buildHasNoWarnings(label) {
  const out = run('dotnet', ['build', ...lockFree], { cwd: app });
  if (!/\b0 Warning\(s\)/.test(out)) { console.error(out); throw new Error(`${label}: build has warnings`); }
  console.log(`   build: 0 warnings (${label})`);
}
function passes(label, args, expected) {
  const out = run('dotnet', ['test', ...lockFree, ...args], { cwd: app });
  const succeeded = Number(/succeeded:\s*(\d+)/.exec(out)?.[1] ?? 0);
  if (expected !== undefined && succeeded !== expected) { console.error(out); throw new Error(`${label}: expected ${expected} passing tests, got ${succeeded}`); }
  console.log(`   test: ${succeeded} passed (${label})`);
}
function isRed(label, args, mustMention) {
  const out = run('dotnet', ['test', ...lockFree, ...args], { cwd: app, expectFailure: true });
  for (const text of mustMention) if (!out.includes(text)) { console.error(out); throw new Error(`${label}: red, but the output lacks "${text}"`); }
  console.log(`   test: red first, as designed (${label})`);
}
function hasSqlServer() {
  if ((process.env.MODERATO_TEST_SQL ?? '').trim()) return true;
  return spawnSync('docker', ['info'], { stdio: 'ignore' }).status === 0;
}

try {
  if (!process.argv.includes('--no-pack')) {
    step('pack the packages and the templates');
    execFileSync(process.execPath, [join(root, 'scripts', 'pack-local.mjs')], { cwd: root, stdio: 'inherit' });
  }
  else {
    step('repack the templates only');
    for (const f of readdirSync(feed)) if (/^Moderato\.Templates\./.test(f)) rmSync(join(feed, f));
    execFileSync('dotnet', ['pack', 'src/dotnet/Moderato.Templates', '-c', 'Release', '-o', feed, '-nologo'], { cwd: root, stdio: 'ignore' });
  }
  const templatesPackage = readdirSync(feed).find((f) => /^Moderato\.Templates\.[\d.]+.*\.nupkg$/.test(f));
  if (!templatesPackage) throw new Error(`No Moderato.Templates package in ${feed}`);

  step(`install ${templatesPackage} into an isolated hive`);
  dotnetNew(['install', join(feed, templatesPackage)]);
  const listed = run('dotnet', ['new', 'list', 'moderato', '--debug:custom-hive', hive]);
  for (const shortName of ['moderato-app', 'moderato-module', 'moderato-feature']) {
    if (!listed.includes(shortName)) { console.error(listed); throw new Error(`Template ${shortName} is not installed`); }
  }

  step(`moderato-app -n ${APP}`);
  dotnetNew(['moderato-app', '-n', APP, '--local-feed', toPosix(feed)], work);
  run('dotnet', ['build-server', 'shutdown'], { cwd: app });
  buildHasNoWarnings('app, no modules');
  passes('app', [], 3);

  step(`moderato-module -n ${MODULE} --app ${APP} --integration ${INTEGRATION}`);
  const moduleOut = dotnetNew(['moderato-module', '-n', MODULE, '--app', APP, '--integration', INTEGRATION], app);
  if (!/Successfully added project\(s\) to a solution file/.test(moduleOut)) { console.error(moduleOut); throw new Error('The module projects were not added to the solution'); }
  const hostDir = ['src', `${APP}.Host`];
  const wiredHost = wireModuleIntoHost({ module: MODULE }, {
    program: read(...hostDir, 'Program.cs'),
    settings: read(...hostDir, 'HostSettings.cs'),
    migrations: read(...hostDir, 'Migrations', 'DatabaseMigrations.cs'),
  });
  write([...hostDir, 'Program.cs'], wiredHost.program);
  write([...hostDir, 'HostSettings.cs'], wiredHost.settings);
  write([...hostDir, 'Migrations', 'DatabaseMigrations.cs'], wiredHost.migrations);
  write([...hostDir, 'appsettings.json'], addHttpClientSetting(read(...hostDir, 'appsettings.json'), kebab(INTEGRATION), 'https://integration.example.com/v1/'));
  buildHasNoWarnings('app + module');
  passes('app + module', [], 3 + 6 + 2);   // app: 3; module conventions: 6; module domain tests: 2

  for (const feature of features) {
    step(`moderato-feature -n ${feature.name} --module ${MODULE} --aggregate ${feature.aggregate} --kind ${feature.kind}`);
    dotnetNew(['moderato-feature', '-n', feature.name, '--module', MODULE, '--aggregate', feature.aggregate, '--kind', feature.kind, '--app', APP], app);
    const moduleDir = ['src', MODULE];
    const wired = wireFeatureIntoModule({ module: MODULE, area: feature.area, feature: feature.name }, {
      module: read(...moduleDir, `${MODULE}.Module`, `${MODULE}Module.cs`),
      permissions: read(...moduleDir, `${MODULE}.Application.Contracts`, `${MODULE}Permissions.cs`),
    });
    write([...moduleDir, `${MODULE}.Module`, `${MODULE}Module.cs`], wired.module);
    write([...moduleDir, `${MODULE}.Application.Contracts`, `${MODULE}Permissions.cs`], wired.permissions);
    if (feature.kind === 'command') {
      const key = `${kebab(feature.area)}.${kebab(feature.name)}-not-allowed`;
      for (const [locale, text] of [['en', 'Not allowed.'], ['nl', 'Niet toegestaan.']]) {
        const file = [...moduleDir, `${MODULE}.Domain.Shared`, 'locales', `${locale}.json`];
        write(file, addTranslation(read(...file), key, text));
      }
    }
  }
  buildHasNoWarnings('app + module + features');
  passes('conventions with the features mapped', ['--project', join('tests', `${APP}.ConventionTests`)]);
  isRed('domain tests', ['--project', join('tests', `${MODULE}.Domain.Tests`)], ['AddProduct has no rules yet', 'ListProducts has no specification yet']);

  if (hasSqlServer()) {
    step('slow tests of the generated module (SQL Server available)');
    passes('the host is ready on the migrated database', ['-p:ModeratoSlowTests=true', '--project', join('tests', `${MODULE}.IntegrationTests`), '--filter-class', `*HostingTheModule`], 1);
    isRed('integration tests', ['-p:ModeratoSlowTests=true', '--project', join('tests', `${MODULE}.IntegrationTests`)], ['AddProductOverHttp']);
  } else console.log('\n(no MODERATO_TEST_SQL and no Docker daemon: slow tests of the generated module skipped)');

  console.log('\nTemplate smoke test passed: moderato-app, moderato-module and moderato-feature generate a tree that builds and tests against the packed packages.');
} catch (error) {
  console.error(`\nTemplate smoke test failed: ${error.message}`);
  console.error(`Generated folder kept for inspection: ${work}`);
  process.exit(1);
}
if (keep) console.log(`Generated folder: ${work}`);
else rmSync(work, { recursive: true, force: true });
