#!/usr/bin/env node
// End-to-end tests against the real host (frontend-testing skill). Run in the app folder.
//   node scripts/e2e/run.mjs                    E2E-fast, every area
//   node scripts/e2e/run.mjs --affected         only the areas the change touches (scripts/e2e/affected-tags.mjs); none: exit 0
//   node scripts/e2e/run.mjs --grep @booking    one or more tags ("@catalog|@booking")
//   node scripts/e2e/run.mjs --full             E2E-full: the host through tools/E2eHost on its production adapters (Service Bus: MODERATO_TEST_SERVICEBUS)
//   node scripts/e2e/run.mjs --check-host       only: does tools/E2eHost start with src/ModeratoApp.Host as content root? No browser, no frontend, no Service Bus
//   --no-build: reuse the last build · --keep: keep the database
// Needs MODERATO_TEST_SQL (server level). Per run: a fresh database moderatoapp_e2e_<random>, migrated (src/ModeratoApp.Migrator) and seeded; FakeOidc
// (:5290, personas.json; only when the app has sign-in) and the host (https://localhost:7180, serves src/web/app/dist) as processes;
// Playwright (Chromium) against it. Logs: artifacts/e2e/*.log. Everything is stopped and the database dropped afterwards.
import { execFileSync, spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { existsSync, mkdirSync, openSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const args = process.argv.slice(2);
const has = (name) => args.includes(name);
const option = (name) => (has(name) ? args[args.indexOf(name) + 1] : undefined);
const checkHost = has('--check-host');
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
if (checkHost && !hasE2eHost) {
  console.log('e2e: --check-host: the app has no tools/E2eHost; nothing to check.');
  process.exit(0);
}
if (has('--full') && !hasE2eHost) console.log('e2e: --full: the app runs in-process adapters in every environment; running E2E-fast.');
const hostProject = (has('--full') || checkHost) && hasE2eHost ? 'tools/E2eHost' : 'src/ModeratoApp.Host';

const started = Date.now();
if (!has('--no-build')) {
  for (const project of [hostProject, 'src/ModeratoApp.Migrator', 'tools/E2eDatabase', ...(hasFakeOidc && !checkHost ? ['tools/FakeOidc'] : [])]) run('dotnet', ['build', project, '-nologo', '-v', 'q']);
  if (!checkHost) run('pnpm', ['turbo', 'run', 'build', '--filter=@moderatoapp/web...']);
}

const database = `moderatoapp_e2e_${randomBytes(6).toString('hex')}`;
const connectionString = execFileSync('dotnet', dotnetRun('tools/E2eDatabase', 'create', database), { cwd: root, encoding: 'utf8' }).trim();
const env = {
  ...process.env,
  ConnectionStrings__Default: connectionString,
  ConnectionStrings__Audit: connectionString,
  ConnectionStrings__Identity: connectionString,
  ConnectionStrings__Jobs: connectionString,
  Moderato__Frontend__Path: resolve(root, 'src/web/app/dist'),
  // --auth local: the Migrator adds this account (AddFirstAdmin), the flow signs in with it.
  Moderato__Identity__FirstAdmin__Email: 'first-admin@e2e.test',
  Moderato__Identity__FirstAdmin__Password: `One-time-1-${randomBytes(12).toString('hex')}`,
  Moderato__Identity__Passwords__Peppers__v1: randomBytes(32).toString('hex'),
};
// The host starts without its Service Bus (it keeps retrying in the background): enough for --check-host.
if (checkHost) env.MODERATO_TEST_SERVICEBUS ||= 'Endpoint=sb://localhost;SharedAccessKeyName=none;SharedAccessKey=none;UseDevelopmentEmulator=true;';

const processes = new Map();
function start(name, project) {
  mkdirSync(logs, { recursive: true });
  const log = openSync(resolve(logs, `${name}.log`), 'w');
  // Own process group: stopping it stops dotnet run and the app it started.
  processes.set(name, spawn('dotnet', dotnetRun(project), { cwd: root, env, detached: true, stdio: ['ignore', log, log] }));
}

async function stop(child) {
  const signal = (name) => {
    try {
      process.kill(-child.pid, name);
    } catch {
      // already gone
    }
  };
  if (child.exitCode !== null || child.signalCode !== null) return;
  const exited = new Promise((done) => child.once('exit', done));
  signal('SIGTERM');
  const patience = setTimeout(() => signal('SIGKILL'), 40_000);   // longer than the host's own shutdown timeout
  await exited;
  clearTimeout(patience);
}

async function waitUntil(isReady, name, expected) {
  for (let i = 0; i < 120; i++) {
    if (await isReady()) return;
    if (processes.get(name).exitCode !== null) throw new Error(`e2e: ${name} stopped at start (see artifacts/e2e/${name}.log).`);
    await new Promise((done) => setTimeout(done, 500));
  }
  throw new Error(`e2e: ${name} did not ${expected} within 60 s (see artifacts/e2e/${name}.log).`);
}
const answers = (url) => fetch(url).then((response) => response.ok, () => false);   // false: not listening yet
const waitFor = (url, name) => waitUntil(() => answers(url), name, `answer ${url}`);

async function checkTheHost() {
  const contentRoot = `content root ${resolve(root, 'src/ModeratoApp.Host')}`;
  start('host', hostProject);
  await waitUntil(() => readFileSync(resolve(logs, 'host.log'), 'utf8').includes(contentRoot), 'host', `report ${contentRoot}`);
  await waitFor('http://localhost:5180/health/ready', 'host');
  console.log('e2e: tools/E2eHost starts and is ready.');
}

async function runTheFlows() {
  run('dotnet', dotnetRun('src/ModeratoApp.Host', '--', 'seed'), { env });
  if (hasFakeOidc) start('fake-oidc', 'tools/FakeOidc');
  start('host', hostProject);
  if (hasFakeOidc) await waitFor('http://localhost:5290/.well-known/openid-configuration', 'fake-oidc');
  await waitFor('http://localhost:5180/health/ready', 'host');
  console.log(`e2e: environment ready after ${Math.round((Date.now() - started) / 1000)} s; running ${grep ?? 'every area'}.`);
  try {
    run('pnpm', ['--filter', '@moderatoapp/e2e', 'e2e', ...(grep ? ['--grep', grep] : [])], { env });
    return 0;
  } catch {
    return 1;
  }
}

let exitCode = 1;
try {
  run('dotnet', dotnetRun('src/ModeratoApp.Migrator'), { env });
  if (checkHost) {
    await checkTheHost();
    exitCode = 0;
  } else exitCode = await runTheFlows();
} finally {
  await Promise.all([...processes.values()].map(stop));   // the ports are free for the next run
  if (!has('--keep')) execFileSync('dotnet', dotnetRun('tools/E2eDatabase', 'drop', database), { cwd: root, stdio: 'ignore' });
  console.log(`e2e: done in ${Math.round((Date.now() - started) / 1000)} s.`);
}
process.exit(exitCode);
