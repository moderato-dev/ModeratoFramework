#!/usr/bin/env node
// End-to-end tests against the real host (frontend-testing skill). Run in the app folder.
//   node scripts/e2e/run.mjs                    E2E-fast, every area
//   node scripts/e2e/run.mjs --affected         only the areas the change touches (scripts/e2e/affected-tags.mjs); none: exit 0
//   node scripts/e2e/run.mjs --grep @booking    one or more tags ("@catalog|@booking")
//   node scripts/e2e/run.mjs --full             E2E-full: the host through tools/E2eHost on its production adapters (Service Bus: MODERATO_TEST_SERVICEBUS)
//   --no-build: reuse the last build · --keep: keep the database
// Needs MODERATO_TEST_SQL (server level). Per run: a fresh database moderatoapp_e2e_<random>, migrated (src/ModeratoApp.Migrator) and seeded; FakeOidc
// (:5290, personas.json; only when the app has sign-in) and the host (https://localhost:7180, serves src/js/apps/web/dist) as processes;
// Playwright (Chromium) against it. Logs: artifacts/e2e/*.log. Everything is stopped and the database dropped afterwards.
import { execFileSync, spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { existsSync, mkdirSync, openSync } from 'node:fs';
import { resolve } from 'node:path';

const args = process.argv.slice(2);
const has = (name) => args.includes(name);
const option = (name) => (has(name) ? args[args.indexOf(name) + 1] : undefined);
const root = process.cwd();
const logs = resolve(root, 'artifacts/e2e');
const run = (command, commandArgs, options = {}) => execFileSync(command, commandArgs, { cwd: root, stdio: 'inherit', ...options });
const hasFakeOidc = existsSync(resolve(root, 'tools/FakeOidc'));   // not generated with --auth none
const dotnetRun = (project, ...rest) => ['run', '--no-build', '--project', project, ...rest];

let grep = option('--grep');
if (has('--affected')) {
  grep = execFileSync('node', ['scripts/e2e/affected-tags.mjs'], { cwd: root, encoding: 'utf8' }).trim();
  if (!grep) {
    console.log('e2e: the change touches no end-to-end area; nothing to run.');
    process.exit(0);
  }
}
if (!process.env.MODERATO_TEST_SQL) {
  console.error('e2e: set MODERATO_TEST_SQL (devcontainer: eval "$(bash scripts/dev/start-sql.sh)").');
  process.exit(2);
}
// The host chooses in-process adapters in Development; E2E-full serves it through tools/E2eHost, which replaces them in code
// (generated with Hangfire or Azure Service Bus only: without either, every environment runs in-process and --full = E2E-fast).
const hasE2eHost = existsSync(resolve(root, 'tools/E2eHost'));
if (has('--full') && !hasE2eHost) console.log('e2e: --full: the app runs in-process adapters in every environment; running E2E-fast.');
const hostProject = has('--full') && hasE2eHost ? 'tools/E2eHost' : 'src/ModeratoApp.Host';

const started = Date.now();
if (!has('--no-build')) {
  for (const project of [hostProject, 'src/ModeratoApp.Migrator', ...(hasFakeOidc ? ['tools/FakeOidc'] : []), 'tools/E2eDatabase']) run('dotnet', ['build', project, '-nologo', '-v', 'q']);
  run('pnpm', ['turbo', 'run', 'build', '--filter=@moderatoapp/web...']);
}

const database = `moderatoapp_e2e_${randomBytes(6).toString('hex')}`;
const connectionString = execFileSync('dotnet', dotnetRun('tools/E2eDatabase', 'create', database), { cwd: root, encoding: 'utf8' }).trim();
const env = {
  ...process.env,
  ConnectionStrings__Default: connectionString,
  ConnectionStrings__Audit: connectionString,
  ConnectionStrings__Identity: connectionString,
  ConnectionStrings__Jobs: connectionString,
  Host__FrontendPath: resolve(root, 'src/js/apps/web/dist'),
};

const processes = [];
function start(name, project) {
  mkdirSync(logs, { recursive: true });
  const log = openSync(resolve(logs, `${name}.log`), 'w');
  // Own process group: stopping it stops dotnet run and the app it started.
  processes.push(spawn('dotnet', dotnetRun(project), { cwd: root, env, detached: true, stdio: ['ignore', log, log] }));
}

async function waitFor(url, name) {
  for (let i = 0; i < 120; i++) {
    try {
      if ((await fetch(url)).ok) return;
    } catch {
      // not listening yet
    }
    await new Promise((done) => setTimeout(done, 500));
  }
  throw new Error(`e2e: ${name} did not answer ${url} within 60 s (see artifacts/e2e/${name}.log).`);
}

let exitCode = 1;
try {
  run('dotnet', dotnetRun('src/ModeratoApp.Migrator'), { env });
  run('dotnet', dotnetRun('src/ModeratoApp.Host', '--', 'seed'), { env });
  if (hasFakeOidc) start('fake-oidc', 'tools/FakeOidc');
  start('host', hostProject);
  if (hasFakeOidc) await waitFor('http://localhost:5290/.well-known/openid-configuration', 'fake-oidc');
  await waitFor('http://localhost:5180/health/ready', 'host');
  console.log(`e2e: environment ready after ${Math.round((Date.now() - started) / 1000)} s; running ${grep ?? 'every area'}.`);
  try {
    run('pnpm', ['--filter', '@moderatoapp/e2e', 'e2e', ...(grep ? ['--grep', grep] : [])]);
    exitCode = 0;
  } catch {
    exitCode = 1;
  }
} finally {
  for (const child of processes) {
    try {
      process.kill(-child.pid, 'SIGTERM');
    } catch {
      // already gone
    }
  }
  if (!has('--keep')) execFileSync('dotnet', dotnetRun('tools/E2eDatabase', 'drop', database), { cwd: root, stdio: 'ignore' });
  console.log(`e2e: done in ${Math.round((Date.now() - started) / 1000)} s.`);
}
process.exit(exitCode);
