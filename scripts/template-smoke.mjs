#!/usr/bin/env node
// Slow gate for the dotnet new templates: packs everything locally, installs Moderato.Templates into an isolated template hive,
// generates app (with the worker host) -> module -> features in a temp folder OUTSIDE the repo (no parent Directory.Build.props leaks in), applies the
// manual wiring the templates print, and builds and tests the result against the packed packages.
// Usage: node scripts/template-smoke.mjs [--pack | --no-pack] [--keep]
//   (default)  pack .nuget-local/ and .npm-local/ unless their stamp matches the pack inputs (scripts/lib/pack-inputs.mjs, #128)
//   --pack     always pack
//   --no-pack  reuse the current .nuget-local/, repack the templates only
//   --write-fixture  write the generators' fixtures of the ListProducts and GetProduct operations instead of comparing them (after a change of the query or get template)
//   --keep     keep the generated folder (its path is printed)
// Frontend: the generated app's pnpm workspace resolves @moderato-dev/* from tarballs (scripts/pack-local-js.mjs, .npm-local/); the smoke test
// installs it, generates the API client from the host's OpenAPI document, generates a frontend feature and builds, lints, typechecks and tests.
// Slow (integration) tests of the generated module run when MODERATO_TEST_SQL is set or a Docker daemon answers; then one SQL Server
// container (scripts/lib/test-sql.mjs) serves every slow stage through MODERATO_TEST_SQL instead of a Testcontainers start per stage (#114).
import { execFileSync, spawnSync } from 'node:child_process';
import { appendFileSync, existsSync, mkdtempSync, mkdirSync, rmSync, readFileSync, writeFileSync, readdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { repoRoot, toPosix } from './lib/paths.mjs';
import { walk } from './lib/walk.mjs';
import { LOCAL_PACKAGES } from './lib/nuget.mjs';
import { startTestSqlServer } from './lib/test-sql.mjs';
import { phaseTimer, formatDuration } from './lib/phases.mjs';
import { currentPackInputsHash, readPackStamp, packIsCurrent } from './lib/pack-inputs.mjs';
import { wireFeatureIntoModule, wireFeatureIntoWebApp, addTranslation, addHttpClientSetting, kebab, operationOf } from './lib/templates.mjs';

const root = repoRoot(import.meta.url);
const feed = join(root, '.nuget-local');
const jsFeed = join(root, '.npm-local');
const keep = process.argv.includes('--keep');
// The generated nuget.config (--local-feed) sets <feed>-packages as packages folder; NUGET_PACKAGES would override it, so it is pinned to the same folder.
const consumer = { ...process.env, NUGET_PACKAGES: join(root, LOCAL_PACKAGES) };
const work = mkdtempSync(join(tmpdir(), 'moderato-template-smoke-'));
const hive = join(work, 'hive');
const app = join(work, 'Ticketing');
mkdirSync(hive);
// An app lives in a git repository: MinVer (ADR-0046) warns outside one, and CI (CI=true) keeps that warning, an error.
for (const args of [['init', '-q'], ['-c', 'user.name=smoke', '-c', 'user.email=smoke@example.invalid', 'commit', '-q', '--allow-empty', '-m', 'smoke']]) execFileSync('git', args, { cwd: work });

const APP = 'Ticketing';
const MODULE = 'Catalog';
const INTEGRATION = 'Sanctions';
const WORDS_MODULE = 'HROrders2Go';   // an acronym, more words and a digit: its names, route and client folder must agree (#449)
const features = [
  { name: 'AddProduct', aggregate: 'Product', area: 'Products', kind: 'command', action: 'add' },
  { name: 'ListProducts', aggregate: 'Product', area: 'Products', kind: 'query', action: 'list' },
  { name: 'GetProduct', aggregate: 'Product', area: 'Products', kind: 'get', action: 'get' },
  { name: 'FindProducts', aggregate: 'Product', area: 'Products', kind: 'lookup', action: 'find' },
];

const APP_TESTS = 6 + 1 + 1 + 9 + 1 + 1 + 1 + 3 + 12 + 1 + 1 + 5 + 2;   // app conventions: 6 (API 3, OpenAPI drift 1, a document per module 1, no migrations in the host 1); locale files = languages.json: 1; ServingTheFrontend: 1 + 1 + 9 + 1; emulator config: 1; fake identity provider: 3; background work with --worker: 12 (web host 9, with the worker 3); worker tenants = host tenants: 1; module folders: 1; ProbingTheWorkerHealth: 5; CheckingTheWorkerDatabase: 2
const MODULE_CONVENTION_TESTS = 18 + 1 + 1 + 1 + 1;   // the classes moderato-module adds to the app: FollowingThe<Module>Conventions 18; auditing: aggregates 1, reads 1; string columns 1; units of the entities 1
const FRONTEND_FEATURE = 'products';
const timer = phaseTimer();
const step = (text) => { timer.start(text); console.log(`\n== ${text}`); };
/** Runs fn and returns [its result, ' 12s'] for the progress lines. */
const timed = (fn) => { const at = performance.now(); const result = fn(); return [result, ` ${formatDuration(performance.now() - at)}`]; };
function run(cmd, args, { cwd = work, expectFailure = false, shell = false, env = consumer } = {}) {
  const result = spawnSync(cmd, args, { cwd, shell, env, encoding: 'utf8', maxBuffer: 256 * 1024 * 1024 });
  const output = `${result.stdout ?? ''}${result.stderr ?? ''}`;
  const failed = result.status !== 0;
  if (failed !== expectFailure) {
    console.error(output);
    throw Object.assign(new Error(`${cmd} ${args.join(' ')} ${expectFailure ? 'should have failed' : `failed (exit ${result.status})`}`), { output });
  }
  return output;
}
const isWindows = process.platform === 'win32';
/** pnpm is a .cmd shim on Windows. */
const pnpm = (args, cwd = app) => run(isWindows ? 'pnpm.cmd' : 'pnpm', args, { cwd, shell: isWindows });
const dotnetNew = (args, cwd) => run('dotnet', ['new', ...args, '--debug:custom-hive', hive], { cwd });
const read = (...p) => readFileSync(join(app, ...p), 'utf8');
const write = (p, text) => writeFileSync(join(app, ...p), text);
const lockFree = ['-p:RestoreLockedMode=false', '-nologo'];   // no lock files yet; CI would otherwise restore locked
const built = '--no-build';   // the tree was just built with the same properties (#128): test without a second build

function buildHasNoWarnings(label, args = []) {
  const [out, took] = timed(() => run('dotnet', ['build', ...lockFree, ...args], { cwd: app }));
  if (!/\b0 Warning\(s\)/.test(out)) { console.error(out); throw new Error(`${label}: build has warnings`); }
  console.log(`   build: 0 warnings (${label})${took}`);
}
function passes(label, args, expected) {
  const [out, took] = timed(() => run('dotnet', ['test', ...lockFree, ...args], { cwd: app }));
  const succeeded = Number(/succeeded:\s*(\d+)/.exec(out)?.[1] ?? 0);
  if (expected !== undefined && succeeded !== expected) { console.error(out); throw new Error(`${label}: expected ${expected} passing tests, got ${succeeded}`); }
  console.log(`   test: ${succeeded} passed (${label})${took}`);
}
function isRed(label, args, mustMention) {
  const [out, took] = timed(() => run('dotnet', ['test', ...lockFree, ...args], { cwd: app, expectFailure: true }));
  for (const text of mustMention) if (!out.includes(text)) { console.error(out); throw new Error(`${label}: red, but the output lacks "${text}"`); }
  console.log(`   test: red until implemented, as designed (${label})${took}`);
}
const hasDocker = () => spawnSync('docker', ['info'], { stdio: 'ignore' }).status === 0;
let sqlContainer;

try {
  if (!process.argv.includes('--no-pack')) {
    // A pack whose stamp matches the working tree is the output of the same inputs (pack-local, pack-smoke or an earlier smoke run).
    const inputs = currentPackInputsHash(root);
    const force = process.argv.includes('--pack');
    for (const [what, script, out] of [['the packages and the templates', 'pack-local.mjs', feed], ['the JavaScript packages', 'pack-local-js.mjs', jsFeed]]) {
      if (!force && packIsCurrent(readPackStamp(out), inputs)) { console.log(`\n== ${what}: current pack reused (inputs unchanged; --pack forces)`); continue; }
      step(`pack ${what}`);
      execFileSync(process.execPath, [join(root, 'scripts', script)], { cwd: root, stdio: 'inherit' });
    }
  }
  else {
    step('repack the templates only');
    for (const f of readdirSync(feed)) if (/^Moderato\.Templates\./.test(f)) rmSync(join(feed, f));
    execFileSync('dotnet', ['pack', 'src/dotnet/Tooling/Moderato.Templates', '-c', 'Release', '-o', feed, '-nologo'], { cwd: root, stdio: 'ignore' });
  }
  const templatesPackage = readdirSync(feed).find((f) => /^Moderato\.Templates\.[\d.]+.*\.nupkg$/.test(f));
  if (!templatesPackage) throw new Error(`No Moderato.Templates package in ${feed}`);

  step(`install ${templatesPackage} into an isolated hive`);
  dotnetNew(['install', join(feed, templatesPackage)]);
  const listed = run('dotnet', ['new', 'list', 'moderato', '--debug:custom-hive', hive]);
  for (const shortName of ['moderato-app', 'moderato-module', 'moderato-feature']) {
    if (!listed.includes(shortName)) { console.error(listed); throw new Error(`Template ${shortName} is not installed`); }
  }

  // --auth is required (ADR-0036); the variants without the full run: none (no sign-in; its own short run below), windows (Negotiate
  // next to the fake provider) and local (Identity accounts in the identity module, next to the fake provider).
  step('moderato-app without --auth fails; --auth none, windows, local and --api-auth bearer generate and build');
  if (!/auth/.test(run('dotnet', ['new', 'moderato-app', '-n', 'NoAuth', '--tenant-resolvers', 'path', '--tenant-catalog', 'configuration', '--user-scope', 'provider', '--debug:custom-hive', hive], { cwd: work, expectFailure: true }))) throw new Error('moderato-app without --auth should name the missing auth option');
  if (existsSync(join(work, 'NoAuth', 'NoAuth.slnx'))) throw new Error('moderato-app without --auth generated an app');
  dotnetNew(['moderato-app', '-n', 'NoSignIn', '--auth', 'none', '--tenant-resolvers', 'header', '--tenant-catalog', 'configuration', '--user-scope', 'provider', '--local-feed', toPosix(feed), '--local-js', toPosix(jsFeed)], work);
  const noSignIn = (...path) => join(work, 'NoSignIn', ...path);
  const noSignInHost = readFileSync(noSignIn('src', 'NoSignIn.Host', 'Setup', 'SignIn.cs'), 'utf8') + readFileSync(noSignIn('src', 'NoSignIn.Host', 'appsettings.json'), 'utf8');
  if (/Bff|Bearer|"Authentication"|AddAuthentication/.test(noSignInHost) || existsSync(noSignIn('tools', 'FakeOidc')) || existsSync(noSignIn('personas.json'))) throw new Error('--auth none still generates sign-in');
  // Default adapters (--jobs inmemory, --messaging inprocess): only the in-process ones, no Hangfire or Service Bus package (#210).
  const noSignInPackages = ['Host', 'Migrator'].map((p) => readFileSync(noSignIn('src', `NoSignIn.${p}`, `NoSignIn.${p}.csproj`), 'utf8')).join('');
  if (/Moderato\.Jobs\.Hangfire|Moderato\.Messaging\.AzureServiceBus/.test(noSignInPackages)) throw new Error('the default adapters still reference Hangfire or Service Bus');
  if (existsSync(noSignIn('tools', 'E2eHost'))) throw new Error('the default adapters still generate tools/E2eHost (E2E-full on the production adapters)');
  if (/framework #210|not available/.test(readFileSync(noSignIn('scripts', 'e2e', 'run.mjs'), 'utf8'))) throw new Error('scripts/e2e/run.mjs still disables --full');
  dotnetNew(['moderato-app', '-n', 'WindowsSignIn', '--auth', 'windows', '--tenant-resolvers', 'subdomain', '--tenant-catalog', 'database', '--user-scope', 'provider', '--local-feed', toPosix(feed), '--local-js', toPosix(jsFeed)], work);
  if (!readFileSync(join(work, 'WindowsSignIn', 'src', 'WindowsSignIn.Host', 'Setup', 'SignIn.cs'), 'utf8').includes('AddModeratoBffWindowsSignIn()')) throw new Error('--auth windows does not add the windows sign-in scheme');
  if (existsSync(join(work, 'WindowsSignIn', 'src', 'WindowsSignIn.Host', 'SignInSchemeGuard.cs'))) throw new Error('--auth windows still generates the start-up guard');
  if (existsSync(join(work, 'NoSignIn', 'src', 'NoSignIn.Host', 'SignInSchemeGuard.cs'))) throw new Error('--auth none generates the start-up guard');
  dotnetNew(['moderato-app', '-n', 'LocalSignIn', '--auth', 'local', '--tenant-resolvers', 'session', '--tenant-catalog', 'configuration', '--user-scope', 'per-tenant', '--local-feed', toPosix(feed), '--local-js', toPosix(jsFeed)], work);
  const localHost = readFileSync(join(work, 'LocalSignIn', 'src', 'LocalSignIn.Host', 'Setup', 'SignIn.cs'), 'utf8');
  if (!localHost.includes('AddModeratoBffLocalSignIn<IdentityModuleUser>()') || !localHost.includes('AddIdentityModule(')) throw new Error('--auth local does not add the identity module and the local sign-in scheme');
  if (!readFileSync(join(work, 'LocalSignIn', 'src', 'LocalSignIn.Migrator', 'DatabaseMigrations.cs'), 'utf8').includes('.AddIdentity(hasUsersPerTenant: true)')) throw new Error('--auth local does not migrate the identity module');
  const localTopics = JSON.parse(readFileSync(join(work, 'LocalSignIn', 'compose', 'servicebus-emulator.json'), 'utf8')).UserConfig.Namespaces[0].Topics;
  if (localTopics.map((topic) => topic.Name).join() !== 'identity') throw new Error('--auth local: the emulator config lacks the topic of the identity module');
  if (existsSync(join(work, 'LocalSignIn', 'src', 'LocalSignIn.Host', 'SignInSchemeGuard.cs'))) throw new Error('--auth local still generates the start-up guard');
  // --api-auth bearer (#207): one line in Setup/SignIn.cs, no BFF package.
  dotnetNew(['moderato-app', '-n', 'BearerApi', '--auth', 'oidc', '--tenant-resolvers', 'claim', '--tenant-catalog', 'configuration', '--user-scope', 'provider', '--api-auth', 'bearer', '--local-feed', toPosix(feed), '--local-js', toPosix(jsFeed)], work);
  const bearerHost = readFileSync(join(work, 'BearerApi', 'src', 'BearerApi.Host', 'Setup', 'SignIn.cs'), 'utf8') + readFileSync(join(work, 'BearerApi', 'src', 'BearerApi.Host', 'BearerApi.Host.csproj'), 'utf8');
  if (!/^\s+builder\.AddModeratoBearer\(\);/m.test(bearerHost) || /^\s+builder\.AddModeratoBff|Include="Moderato\.AspNetCore\.Bff/m.test(bearerHost)) throw new Error('--api-auth bearer does not write AddModeratoBearer() alone');
  // --tenant-catalog database --user-scope per-tenant (#273): the tenant and identity modules, the platform admin and its screens; --mcp (#310).
  dotnetNew(['moderato-app', '-n', 'TenantModule', '--auth', 'oidc', '--tenant-resolvers', 'session', '--tenant-catalog', 'database', '--user-scope', 'per-tenant', '--mcp', '--worker', '--tenants', 'contoso,fabrikam', '--local-feed', toPosix(feed), '--local-js', toPosix(jsFeed)], work);
  const tenantModule = (...path) => readFileSync(join(work, 'TenantModule', ...path), 'utf8');
  for (const [file, text] of [
    ['src/TenantModule.Host/Setup/SignIn.cs', 'AddTenantsModule('], ['src/TenantModule.Host/Setup/SignIn.cs', '.UseUsersPerTenant()'], ['src/TenantModule.Worker/AppModules.cs', 'AddTenantsModule('],
    ['src/TenantModule.Migrator/DatabaseMigrations.cs', '.AddTenants()'], ['src/TenantModule.Migrator/DatabaseMigrations.cs', '.AddIdentity(hasUsersPerTenant: true)'],
    ['src/TenantModule.Host/Program.cs', 'app.MapModeratoMcp('], ['src/TenantModule.Migrator/DatabaseMigrations.cs', '.AddAuthorizationServer()'], ['src/web/app/account/main.tsx', 'steps: connectSteps'],
    ['src/TenantModule.Host/Seeding/DemoData.cs', '"fabrikam")'], ['src/web/app/src/home.tsx', '<TenantChooser>'], ['src/web/app/src/Layout.tsx', '<TenantSwitcher />'], ['src/web/app/src/features.ts', 'tenantsFeature,'], ['src/web/app/src/features.ts', 'identityFeature,'],
  ]) if (!tenantModule(...file.split('/')).includes(text)) throw new Error(`--tenant-catalog database: ${file} lacks ${text}`);
  if (!JSON.parse(tenantModule('personas.json')).some((persona) => persona.id === 'platform' && !persona.tenantId)) throw new Error('--tenant-catalog database: personas.json has no platform admin');
  for (const host of ['Host', 'Worker']) if (tenantModule('src', `TenantModule.${host}`, 'appsettings.json').includes('"Tenants"')) throw new Error(`--tenant-catalog database: the ${host} still lists tenants`);
  // --single-tenant (#265): no tenant code in the app or its module.
  dotnetNew(['moderato-app', '-n', 'OneTenant', '--auth', 'local', '--single-tenant', '--worker', '--local-feed', toPosix(feed), '--local-js', toPosix(jsFeed)], work);
  const oneTenant = join(work, 'OneTenant');
  dotnetNew(['moderato-module', '-n', MODULE, '--app', 'OneTenant', '--single-tenant'], oneTenant);
  for (const file of walk(oneTenant).filter((f) => /\.(cs|json|ts|tsx)$/.test(f)))
    if (/AddModeratoMultiTenancy|ITenantContext|TenantIsolation|UsersPerTenant\(|"Tenants"|"tenantId"|tenantPath/.test(readFileSync(join(oneTenant, file), 'utf8'))) throw new Error(`--single-tenant leaves tenant code in ${file}`);
  // Template conditionals inside JSON can leave a trailing comma: every variant's locale files must still parse.
  for (const generated of ['NoSignIn', 'WindowsSignIn', 'LocalSignIn', 'BearerApi', 'TenantModule', 'OneTenant']) {
    const locales = join(work, generated, 'src', 'web', 'app', 'src', 'locales');
    for (const file of readdirSync(locales).filter((f) => f.endsWith('.json'))) {
      try { JSON.parse(readFileSync(join(locales, file), 'utf8')); } catch (error) { throw new Error(`${generated}: locales/${file} is not valid JSON (${error.message})`); }
    }
  }
  // All build (warnings are errors): the build-time OpenAPI run starts the host in Production (windows, local: no Authority, OpenID Connect off).
  for (const generated of ['NoSignIn', 'WindowsSignIn', 'LocalSignIn', 'BearerApi', 'TenantModule', 'OneTenant']) {
    const dir = join(work, generated);
    run('dotnet', ['build', join(dir, `${generated}.slnx`), '-m:1', '-warnaserror', '-v:q', ...lockFree], { cwd: dir });
  }
  rmSync(join(work, 'WindowsSignIn'), { recursive: true, force: true });
  rmSync(join(work, 'BearerApi'), { recursive: true, force: true });
  run('dotnet', ['test', ...lockFree, built, '--project', join('tests', 'TenantModule.ConventionTests')], { cwd: join(work, 'TenantModule') });
  rmSync(join(work, 'TenantModule'), { recursive: true, force: true });
  const oneTenantConventions = ['test', ...lockFree, built, '--project', join('tests', 'OneTenant.ConventionTests')];
  run('dotnet', oneTenantConventions, { cwd: oneTenant, env: { ...consumer, MODERATO_WRITE_EMULATOR_CONFIG: 'compose/servicebus-emulator.json' } });
  run('dotnet', oneTenantConventions.filter((arg) => arg !== built), { cwd: oneTenant });   // the emulator config is copied at build
  rmSync(oneTenant, { recursive: true, force: true });

  // --auth none (ADR-0036, #163): the web app starts without sign-in, a use case generated with --allow-anonymous builds and the app's
  // conventions pass (ServingWithoutSignIn); one generated without it is named by that convention test.
  step('--auth none: module + anonymous feature build, conventions and the web app pass without sign-in');
  const noSignInWeb = noSignIn('src', 'web', 'app', 'src');
  if (readFileSync(join(noSignInWeb, 'Layout.tsx'), 'utf8').includes('useAuth') || !readFileSync(join(noSignInWeb, 'main.tsx'), 'utf8').includes('signIn: false')) throw new Error('--auth none: the web app still expects a signed-in user');
  const inNoSignIn = { cwd: noSignIn() };
  const noSignInConventions = ['--project', join('tests', 'NoSignIn.ConventionTests')];
  // A new app has no modules yet: its OpenAPI document has no paths and api:generate must still pass (#202).
  for (const [cmd, args] of [['install', ['--no-frozen-lockfile', '--prefer-offline']], ['api:generate', []]])
    run(isWindows ? 'pnpm.cmd' : 'pnpm', [cmd, ...args], { cwd: noSignIn(), shell: isWindows });
  console.log('   pnpm api:generate: ok (no modules yet, no paths)');
  dotnetNew(['moderato-module', '-n', WORDS_MODULE, '--app', 'NoSignIn'], noSignIn());
  const noSignInModule = (...p) => noSignIn('src', WORDS_MODULE, ...p);
  for (const id of ['ProductId', 'SupplierId']) writeFileSync(noSignInModule(`${WORDS_MODULE}.Domain.Shared`, `${id}.cs`), `namespace ${WORDS_MODULE}.Domain.Shared;\n\n[Moderato.StronglyTypedValues.StronglyTypedId(Moderato.StronglyTypedValues.GuidKind.SqlServerSequential)]\npublic readonly partial record struct ${id}(Guid Value);\n`);
  const noSignInModuleFile = noSignInModule(`${WORDS_MODULE}.Module`, `${WORDS_MODULE}Module.cs`);
  writeFileSync(noSignInModuleFile, 'using Moderato.StronglyTypedValues;\n' + readFileSync(noSignInModuleFile, 'utf8').replace(`// services.AddStronglyTypedValues(${WORDS_MODULE}StronglyTypedValues.Catalog);`, `services.AddStronglyTypedValues(${WORDS_MODULE}StronglyTypedValues.Catalog);`));
  const noSignInPermissionsFile = noSignInModule(`${WORDS_MODULE}.Application.Contracts`, `${WORDS_MODULE}Permissions.cs`);
  const addNoSignInFeature = (feature, aggregate, allowAnonymous, kind = 'query') => {
    dotnetNew(['moderato-feature', '-n', feature, '--module', WORDS_MODULE, '--aggregate', aggregate, '--kind', kind, '--app', 'NoSignIn', ...(allowAnonymous ? ['--allow-anonymous'] : [])], noSignIn());
    const wired = wireFeatureIntoModule({ module: WORDS_MODULE, area: `${aggregate}s`, feature, allowAnonymous }, { module: readFileSync(noSignInModuleFile, 'utf8'), permissions: readFileSync(noSignInPermissionsFile, 'utf8') });
    writeFileSync(noSignInModuleFile, wired.module);
    writeFileSync(noSignInPermissionsFile, wired.permissions);
    if (kind === 'command' || kind === 'get') {   // its domain error needs a text in each of the app's languages (default en,nl)
      const code = kind === 'get' ? 'not-found' : `${kebab(feature)}-not-allowed`;
      for (const [locale, text] of [['en', 'No.'], ['nl', 'Nee.']]) {
        const file = noSignInModule(`${WORDS_MODULE}.Domain.Shared`, 'locales', `${locale}.json`);
        writeFileSync(file, addTranslation(readFileSync(file, 'utf8'), `${kebab(`${aggregate}s`)}.${code}`, text));
      }
    }
    if (kind === 'command') {   // and so does its audit key
      for (const locale of ['en', 'nl']) {
        const file = noSignInModule(`${WORDS_MODULE}.Domain.Shared`, 'locales', `${locale}.json`);
        writeFileSync(file, addTranslation(readFileSync(file, 'utf8'), `audit.${kebab(`${aggregate}s`)}.${kebab(feature)}`, feature));
      }
    }
  };
  addNoSignInFeature('ListProducts', 'Product', true);
  addNoSignInFeature('AddProduct', 'Product', true, 'command');   // the command branch of --allow-anonymous compiles too
  addNoSignInFeature('GetProduct', 'Product', true, 'get');
  addNoSignInFeature('FindProducts', 'Product', true, 'lookup');
  const anonymousEndpoint = readFileSync(noSignInModule(`${WORDS_MODULE}.Api`, 'Products', 'ListProductsEndpoint.cs'), 'utf8');
  if (!anonymousEndpoint.includes('.AllowAnonymous()') || anonymousEndpoint.includes('RequireAuthorization') || existsSync(noSignInModule(`${WORDS_MODULE}.Application.Contracts`, 'Products', 'ListProductsPermissions.cs'))) throw new Error('moderato-feature --allow-anonymous still requires a permission');
  const noSignInBuild = run('dotnet', ['build', '-m:1', ...lockFree], inNoSignIn);
  if (!/\b0 Warning\(s\)/.test(noSignInBuild)) { console.error(noSignInBuild); throw new Error('--auth none app + module + anonymous feature: build has warnings'); }
  const wordsRoute = `/api/${kebab(WORDS_MODULE)}/products`;
  if (!readFileSync(noSignIn('src', 'NoSignIn.Host', 'openapi', 'NoSignIn.Host.json'), 'utf8').includes(`"${wordsRoute}`)) throw new Error(`module ${WORDS_MODULE}: the host does not serve ${wordsRoute}, the route its generated tests and features call`);
  run('dotnet', ['test', ...lockFree, built, '--project', join('src', WORDS_MODULE, `${WORDS_MODULE}.Domain.Tests`), '--filter-class', '*NamingTheModule'], inNoSignIn);
  // The module ships messages and en + nl: write the emulator topology (the app's languages are en, nl), then the conventions pass.
  run('dotnet', ['test', ...lockFree, built, ...noSignInConventions], { ...inNoSignIn, env: { ...consumer, MODERATO_WRITE_EMULATOR_CONFIG: 'compose/servicebus-emulator.json' } });
  const noSignInGreen = run('dotnet', ['test', ...lockFree, ...noSignInConventions], inNoSignIn);
  console.log(`   test: ${/succeeded:\s*(\d+)/.exec(noSignInGreen)?.[1] ?? '?'} passed (--auth none conventions, anonymous feature mapped)`);
  // As an app from the published feed: its .npmrc reads the token from the environment. A web build of a fresh app warns about nothing (#205).
  appendFileSync(noSignIn('.npmrc'), '\n//npm.pkg.github.com/:_authToken=${MODERATO_PACKAGES_TOKEN}\n');
  const withToken = { ...consumer, MODERATO_PACKAGES_TOKEN: 'smoke' };
  for (const [cmd, args] of [['install', ['--no-frozen-lockfile', '--prefer-offline']], ['api:generate', []], ['build', []], ['lint', []], ['typecheck', []], ['test', []], ['size', []]]) {   // size: no feature page chunk yet (#205)
    const output = run(isWindows ? 'pnpm.cmd' : 'pnpm', [cmd, ...args], { cwd: noSignIn(), shell: isWindows, env: withToken });
    if (cmd === 'build' && /\bWARN|\bwarning\b|chunks are larger/i.test(output)) { console.error(output); throw new Error('the web build of a fresh app warns'); }
  }
  const wordsClient = ['src', 'web', 'api', 'src', kebab(WORDS_MODULE), 'index.ts'];   // what `pnpm gen:feature` imports
  if (!existsSync(noSignIn(...wordsClient))) throw new Error(`module ${WORDS_MODULE}: api:generate did not write ${wordsClient.join('/')}`);
  console.log('   pnpm install, api:generate, build (no warnings), lint, typecheck, test, size: ok (web app without sign-in and feature pages)');
  addNoSignInFeature('ListSuppliers', 'Supplier', false);   // its own area: a second query on /products would need its own route
  run('dotnet', ['build', '-m:1', '--no-restore', ...lockFree], inNoSignIn);
  const noSignInRed = run('dotnet', ['test', ...lockFree, built, ...noSignInConventions], { ...inNoSignIn, expectFailure: true });
  if (!noSignInRed.includes('Every_endpoint_of_the_app_modules_allows_anonymous_access') || !noSignInRed.includes('ListSuppliers')) { console.error(noSignInRed); throw new Error('--auth none: a feature that requires authorization is not named by ServingWithoutSignIn'); }
  if (/failed.*Permissions_are_module_area_action/.test(noSignInRed)) { console.error(noSignInRed); throw new Error(`module ${WORDS_MODULE}: the generated permission does not follow the format`); }
  console.log('   test: red for a feature without --allow-anonymous, as designed (ServingWithoutSignIn)');
  rmSync(noSignIn(), { recursive: true, force: true });

  step(`moderato-app -n ${APP} --auth fake --worker --tenants "contoso, fabrikam" --languages en,fr`);
  dotnetNew(['moderato-app', '-n', APP, '--auth', 'fake', '--tenant-resolvers', 'path', '--tenant-catalog', 'configuration', '--user-scope', 'provider', '--worker', '--tenants', 'contoso, fabrikam', '--languages', 'en,fr', '--local-feed', toPosix(feed), '--local-js', toPosix(jsFeed)], work);
  step('security workflow and triage files (#102)');
  for (const f of ['.github/workflows/ci.yml', 'infra/main.bicep', 'infra/tst.bicepparam']) if (!existsSync(join(app, f))) throw new Error(`The generated app lacks ${f} (#404)`);
  if (existsSync(join(app, 'azure-pipelines.yml')) || existsSync(join(app, '.azuredevops'))) throw new Error('The generated app contains an Azure Pipelines or Azure DevOps file (#404)');
  if (!readFileSync(join(app, 'infra', 'main.bicep'), 'utf8').includes(`param appName string = '${APP}'`)) throw new Error('infra/main.bicep does not carry the app name (#404)');
  for (const f of ['.github/workflows/security.yml', '.gitleaksignore', '.trivyignore', 'ps-rule.yaml', 'renovate.json'])
    if (!existsSync(join(app, f))) throw new Error(`The generated app lacks ${f}`);
  if (!readFileSync(join(app, '.github/workflows/security.yml'), 'utf8').includes('${{ github.workflow }}'))
    throw new Error('The template engine mangled the ${{ }} expressions in security.yml');
  // --worker = Service Bus + Hangfire: E2E-full starts the host through tools/E2eHost, which replaces the in-process adapters in code (#210).
  const e2eHost = read('tools', 'E2eHost', 'Program.cs') + read('tools', 'E2eHost', 'ProductionAdapterHost.cs');
  if (!e2eHost.includes('ReplaceModeratoMessagingTransport') || !e2eHost.includes('ReplaceModeratoJobsAdapter') || !read(`${APP}.slnx`).includes('tools/E2eHost/E2eHost.csproj'))
    throw new Error('--worker: tools/E2eHost does not replace both adapters or is not in the solution');
  if (read('languages.json').trim() !== '{ "base": "en", "extra": ["fr"] }') throw new Error(`--languages en,fr not applied in languages.json: ${read('languages.json')}`);
  // --tenants fills the host and worker settings and the personas; the identity-provider convention test (in the app tests) proves personas == host tenants.
  for (const file of [['src', `${APP}.Host`, 'appsettings.json'], ['src', `${APP}.Worker`, 'appsettings.json'], ['personas.json']]) {
    const text = readFileSync(join(app, ...file), 'utf8');
    if (/acme|globex/i.test(text) || !text.includes('"contoso') || !text.includes('"fabrikam')) throw new Error(`--tenants "contoso, fabrikam" not applied in ${file.join('/')}`);
  }
  // Tenant names live in the settings only: no generated source file (flows, fixtures, tests) spells one.
  for (const file of walk(app, { skip: ['bin', 'obj', 'node_modules'] }).filter((f) => f.endsWith('.cs')))
    if (/\b(contoso|fabrikam|acme|globex)\b/i.test(readFileSync(join(app, file), 'utf8'))) throw new Error(`A tenant name is spelled in ${file}; tests take it from the settings (Tenant, OtherTenant).`);
  run('dotnet', ['build-server', 'shutdown'], { cwd: app });
  buildHasNoWarnings('app, no modules');
  // Publishing the whole solution works and leaves the local tools and the tests out (#197).
  run('dotnet', ['publish', `${APP}.slnx`, '-c', 'Debug', built, ...lockFree], { cwd: app });
  const published = readdirSync(join(app, 'artifacts', 'publish'));
  const missing = ['Host', 'Migrator', 'Worker'].map((name) => `${APP}.${name}`).filter((name) => !published.includes(name));
  const unwanted = published.filter((name) => name.endsWith('Tests') || existsSync(join(app, 'tools', name)));
  if (missing.length > 0 || unwanted.length > 0) throw new Error(`dotnet publish of the solution: missing [${missing}], should be left out [${unwanted}]`);
  console.log(`   publish: ${published.join(', ')}`);
  // The template ships en and nl: the convention test names the mismatch, its write mode makes the locale files match languages.json.
  const webLocales = ['src', 'web', 'app', 'src', 'locales'];
  isRed('locale files of en,fr', [built, '--project', join('tests', `${APP}.ConventionTests`)], ['do not match languages.json', 'fr.json']);
  run('dotnet', ['test', ...lockFree, built, '--project', join('tests', `${APP}.ConventionTests`)], { cwd: app, env: { ...consumer, MODERATO_WRITE_LOCALES: '1' } });
  if (!existsSync(join(app, ...webLocales, 'fr.json')) || existsSync(join(app, ...webLocales, 'nl.json'))) throw new Error('MODERATO_WRITE_LOCALES=1 did not write fr.json and remove nl.json');
  passes('app', [built], APP_TESTS + 3);   // + FlowTests (fast): the Migrator shares the host's settings 1, the tenant names 2

  step(`moderato-module -n ${MODULE} --app ${APP} --integration ${INTEGRATION}`);
  const moduleOut = dotnetNew(['moderato-module', '-n', MODULE, '--app', APP, '--integration', INTEGRATION], app);
  if (!/Successfully added project\(s\) to a solution file/.test(moduleOut)) { console.error(moduleOut); throw new Error('The module projects were not added to the solution'); }
  // No Migrator or host edit: the generated AddReferencedModules() of each picks the module up.
  const hostDir = ['src', `${APP}.Host`];
  write([...hostDir, 'appsettings.json'], addHttpClientSetting(read(...hostDir, 'appsettings.json'), kebab(INTEGRATION), 'https://integration.example.com/v1/'));
  buildHasNoWarnings('app + module');
  // The module registers messages and ships en + nl: regenerate the emulator topology and the locale files, as the convention tests say (they fail while stale).
  isRed('stale emulator config and module locales', [built, '--project', join('tests', `${APP}.ConventionTests`)], ['servicebus-emulator.json is out of date', 'locales/fr.json']);
  run('dotnet', ['test', ...lockFree, built, '--project', join('tests', `${APP}.ConventionTests`)], { cwd: app, env: { ...consumer, MODERATO_WRITE_EMULATOR_CONFIG: 'compose/servicebus-emulator.json', MODERATO_WRITE_LOCALES: '1' } });
  passes('app + module', [], APP_TESTS + 3 + MODULE_CONVENTION_TESTS + 2);   // builds (copies the regenerated emulator config to the test output); + the fast flow test; module domain tests: 2

  // The generated contracts use the aggregate's typed id (the wire-up comment of the endpoint says to create it).
  write(['src', MODULE, `${MODULE}.Domain.Shared`, 'ProductId.cs'], 'namespace Catalog.Domain.Shared;\n\n[Moderato.StronglyTypedValues.StronglyTypedId(Moderato.StronglyTypedValues.GuidKind.SqlServerSequential)]\npublic readonly partial record struct ProductId(Guid Value);\n');
  const moduleFile = ['src', MODULE, `${MODULE}.Module`, `${MODULE}Module.cs`];
  write(moduleFile, 'using Moderato.StronglyTypedValues;\n' + read(...moduleFile).replace(`// services.AddStronglyTypedValues(${MODULE}StronglyTypedValues.Catalog);`, `services.AddStronglyTypedValues(${MODULE}StronglyTypedValues.Catalog);`));
  for (const feature of features) {
    step(`moderato-feature -n ${feature.name} --module ${MODULE} --aggregate ${feature.aggregate} --kind ${feature.kind}`);
    dotnetNew(['moderato-feature', '-n', feature.name, '--module', MODULE, '--aggregate', feature.aggregate, '--kind', feature.kind, '--app', APP], app);
    const moduleDir = ['src', MODULE];
    // ADR-0039: <module>.<area>.<action>, the action without the area noun (catalog.products.add, not .add-product).
    const permission = `${kebab(MODULE)}.${kebab(feature.area)}.${feature.action}`;
    if (!read(...moduleDir, `${MODULE}.Application.Contracts`, feature.area, `${feature.name}Permissions.cs`).includes(`"${permission}"`)) throw new Error(`${feature.name}: the generated permission is not ${permission}`);
    const wired = wireFeatureIntoModule({ module: MODULE, area: feature.area, feature: feature.name }, {
      module: read(...moduleDir, `${MODULE}.Module`, `${MODULE}Module.cs`),
      permissions: read(...moduleDir, `${MODULE}.Application.Contracts`, `${MODULE}Permissions.cs`),
    });
    write([...moduleDir, `${MODULE}.Module`, `${MODULE}Module.cs`], wired.module);
    write([...moduleDir, `${MODULE}.Application.Contracts`, `${MODULE}Permissions.cs`], wired.permissions);
    if (feature.kind === 'command' || feature.kind === 'get') {
      const [key, en, fr] = feature.kind === 'get'
        ? [`${kebab(feature.area)}.not-found`, 'Not found.', 'Introuvable.']
        : [`${kebab(feature.area)}.${kebab(feature.name)}-not-allowed`, 'Not allowed.', 'Non autorisé.'];
      for (const [locale, text] of [['en', en], ['fr', fr]]) {   // the app's languages: en,fr (languages.json)
        const file = [...moduleDir, `${MODULE}.Domain.Shared`, 'locales', `${locale}.json`];
        const withError = addTranslation(read(...file), key, text);
        write(file, feature.kind === 'command' ? addTranslation(withError, `audit.${kebab(feature.area)}.${kebab(feature.name)}`, feature.name) : withError);
      }
    }
  }
  buildHasNoWarnings('app + module + features', ['--no-restore']);   // features add sources only: the module's restore still holds
  passes('conventions with the features mapped', [built, '--project', join('tests', `${APP}.ConventionTests`)]);
  isRed('domain tests', [built, '--project', join('src', MODULE, `${MODULE}.Domain.Tests`)], ['AddProduct has no rules yet']);
  for (const { name } of features.filter(({ kind }) => kind !== 'command')) {
    if (existsSync(join(app, 'src', MODULE, `${MODULE}.Domain.Tests`, 'Products', `${name}Rules.cs`))) throw new Error(`${name}: a read has no domain test (#57)`);
  }

  step('frontend: install, generate the API client from the module documents of the host');
  pnpm(['install', '--no-frozen-lockfile', '--prefer-offline']);
  const apiFile = ['src', `${APP}.Host`, 'openapi', `${kebab(MODULE)}.json`];
  const apiDocument = read(...apiFile);
  if (!apiDocument.includes('"paths"')) throw new Error('The host did not write the OpenAPI document of the module at build.');
  // The generators' tests check the generated pages against these operations: a changed feature template must reach them (#188).
  for (const [kind, operationId] of [['query', 'ListProducts'], ['get', 'GetProduct']]) {
    const fixtureFile = join(root, 'src', 'web', 'packages', 'generators', 'test', 'fixtures', `moderato-feature-${kind}.openapi.json`);
    const operation = JSON.stringify(operationOf(JSON.parse(apiDocument), operationId), null, 2) + '\n';
    if (process.argv.includes('--write-fixture')) {
      mkdirSync(dirname(fixtureFile), { recursive: true });
      writeFileSync(fixtureFile, operation);
      console.log(`   fixture written: ${fixtureFile}`);
    }
    else if (readFileSync(fixtureFile, 'utf8').replace(/\r\n/g, '\n') !== operation) throw new Error(`The ${kind} template documents another ${operationId} operation than the fixture of @moderato-dev/generators: run node scripts/template-smoke.mjs --write-fixture, then the generators' tests.`);
  }
  pnpm(['api:generate']);
  pnpm(['api:check']);
  console.log('   api: client generated, no drift');
  write(apiFile, apiDocument.replace('"paths": {', '"paths": {\n    "/smoke-drift": { "get": { "responses": { "200": { "description": "OK" } } } },'));
  run(isWindows ? 'pnpm.cmd' : 'pnpm', ['api:check'], { cwd: app, shell: isWindows, expectFailure: true });
  write(apiFile, apiDocument);
  console.log('   api: a changed OpenAPI document is reported as drift, as designed');

  step(`pnpm gen:feature --args ${FRONTEND_FEATURE} ${MODULE}`);
  pnpm(['gen:feature', '--args', FRONTEND_FEATURE, MODULE]);
  // The generator lists the feature's end-to-end area next to the template's @app (#58).
  const e2eAreas = JSON.parse(read('src', 'web', 'e2e', 'areas.json')).areas;
  if (!e2eAreas[`@${FRONTEND_FEATURE}`]?.includes(`src/web/features/${FRONTEND_FEATURE}/`) || !e2eAreas['@app']) throw new Error(`pnpm gen:feature did not add @${FRONTEND_FEATURE} to src/web/e2e/areas.json: ${JSON.stringify(e2eAreas)}`);
  const wiredWeb = wireFeatureIntoWebApp({ scope: `@${APP.toLowerCase()}`, feature: FRONTEND_FEATURE }, {
    packageJson: read('src', 'web', 'app', 'package.json'),
    features: read('src', 'web', 'app', 'src', 'features.ts'),
  });
  write(['src', 'web', 'app', 'package.json'], wiredWeb.packageJson);
  write(['src', 'web', 'app', 'src', 'features.ts'], wiredWeb.features);
  pnpm(['install', '--no-frozen-lockfile', '--prefer-offline']);
  for (const script of ['format:check', 'build', 'lint', 'typecheck', 'test', 'size']) {
    const at = performance.now();
    try { pnpm([script]); }
    catch (error) {
      // vitest gives its worker 90 s to start: a loaded machine can miss it (not a test failure); one retry.
      if (script !== 'test' || !/Timeout waiting for worker/.test(String(error.output))) throw error;
      console.log('   pnpm test: a vitest worker did not start in time, retrying once');
      pnpm([script]);
    }
    console.log(`   pnpm ${script}: ok ${formatDuration(performance.now() - at)}`);
  }
  // The Playwright scaffold: it typechecks and lists the home flow (--list starts no browser and no stack).
  pnpm(['--filter', `@${APP.toLowerCase()}/e2e`, 'typecheck']);
  const flows = pnpm(['--filter', `@${APP.toLowerCase()}/e2e`, 'exec', 'playwright', 'test', '--list']);
  if (!/home\.spec\.ts.*start page/.test(flows)) throw new Error(`playwright test --list does not list the home flow:\n${flows}`);
  // pnpm gen:feature wrote the feature's end-to-end folder: spec, actions, a page object per page (#286).
  if (!flows.includes(`${FRONTEND_FEATURE}/${FRONTEND_FEATURE}.spec.ts`)) throw new Error(`playwright test --list does not list the flow of ${FRONTEND_FEATURE}:\n${flows}`);
  console.log('   e2e: @app/e2e typechecks and lists the home flow and the generated feature flow');
  buildHasNoWarnings('app + module + features, built frontend present', ['--no-restore']);
  passes('conventions with the built frontend present', [built, '--project', join('tests', `${APP}.ConventionTests`)], APP_TESTS + MODULE_CONVENTION_TESTS);

  if (!(consumer.MODERATO_TEST_SQL ?? '').trim() && hasDocker()) {
    step('one SQL Server container for every slow stage');
    sqlContainer = startTestSqlServer();
    for (const signal of ['SIGINT', 'SIGTERM']) process.once(signal, () => { sqlContainer.stop(); process.exit(130); });
    consumer.MODERATO_TEST_SQL = sqlContainer.connectionString;
  }
  if ((consumer.MODERATO_TEST_SQL ?? '').trim()) {
    step('slow tests of the generated module (SQL Server available)');
    passes('the module is ready on its migrated database without the app', ['-p:ModeratoSlowTests=true', '--project', join('src', MODULE, `${MODULE}.IntegrationTests`), '--filter-class', `*HostingTheModule`], 1);
    passes('the migrated schema matches the module\'s DbContext', ['-p:ModeratoSlowTests=true', built, '--project', join('src', MODULE, `${MODULE}.IntegrationTests`), '--filter-class', `*MatchingTheSchemaToTheModel`], 1);
    passes('the placeholder flow of the app (a missing database: Moderato.Migrations.Tests)', ['-p:ModeratoSlowTests=true', '--project', join('tests', `${APP}.FlowTests`)], 4);   // + the settings check, the tenant names 2
    isRed('integration tests', ['-p:ModeratoSlowTests=true', built, '--project', join('src', MODULE, `${MODULE}.IntegrationTests`)], ['AddProductOverHttp', 'ListProductsOverHttp', 'GetProductOverHttp', 'FindProductsOverHttp']);
    step('the host of E2E-full (tools/E2eHost) starts');
    run(process.execPath, [join('scripts', 'e2e', 'run.mjs'), '--check-host'], { cwd: app });
    console.log('   e2e: tools/E2eHost starts with the host project as content root and is ready');
  } else console.log('\n(no MODERATO_TEST_SQL and no Docker daemon: slow tests of the generated module skipped)');

  console.log('\nTemplate smoke test passed: moderato-app, moderato-module and moderato-feature generate a tree that builds and tests against the packed packages.');
} catch (error) {
  console.error(`\nTemplate smoke test failed: ${error.message}`);
  console.error(`Generated folder kept for inspection: ${work}`);
  process.exitCode = 1;
} finally {
  sqlContainer?.stop();
  timer.stop();
  console.log(`\n${timer.summary()}`);
}
if (process.exitCode) process.exit();
if (keep) console.log(`Generated folder: ${work}`);
else rmSync(work, { recursive: true, force: true });
