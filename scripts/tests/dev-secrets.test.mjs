import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { chmodSync, cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { execFileSync, spawnSync } from 'node:child_process';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

// #84 / ADR-0017: no secrets in git, also no development ones; secret scanning is clean without exceptions.
const root = join(import.meta.dirname, '..', '..');
const read = (file) => readFileSync(join(root, file), 'utf8');
const tracked = (...patterns) => execFileSync('git', ['ls-files', ...patterns], { cwd: root, encoding: 'utf8' }).trim().split('\n').filter((file) => existsSync(join(root, file)));

describe('no secret in a committed file', () => {
  const rules = [
    { rule: 'a password in a connection string', pattern: /(?:Password|Pwd)\s*=\s*(?!<|\$|\{|"|\.\.\.|…|`|;)[^;\s"'`]{4,}/i },
    { rule: 'a secret setting with a value', pattern: /"[A-Za-z]*(?:Secret|Password|ApiKey)"\s*:\s*"[^"]+"/i },
    { rule: 'a password with a committed value in compose', pattern: /^\s*[A-Z_]*PASSWORD:\s*(?!\$\{[A-Z_]+(?::?\?[^}]*)?\})\S/ },
    { rule: 'a development password default', pattern: /_PASSWORD:-/ },
  ];
  test('settings, compose files and app docs of the templates, the sample and Banking hold none', () => {
    const found = [];
    const files = ['templates', 'samples/Ticketing', 'tests/Banking'].flatMap((folder) =>
      tracked(`${folder}/**appsettings*.json`, `${folder}/**compose*.yaml`, `${folder}/**README.md`, `${folder}/**CLAUDE.md`));
    for (const file of files)
      read(file).split('\n').forEach((line, index) => {
        for (const { rule, pattern } of rules) if (pattern.test(line)) found.push(`${file}:${index + 1} ${rule}`);
      });
    assert.ok(files.length > 10);
    assert.deepEqual(found, []);
  });
  test('gitleaks has no accepted findings', () => {
    for (const file of tracked('**.gitleaksignore', '.gitleaksignore')) assert.deepEqual(read(file).split('\n').filter((line) => line.trim() && !line.startsWith('#')), [], file);
  });
});

describe('removing the local containers without a .env', () => {
  // compose.yaml requires SQL_PASSWORD for every command, `down` too: without a value it exits 1.
  test('every documented `docker compose down -v` sets SQL_PASSWORD', () => {
    const found = tracked('templates/**.md', 'samples/Ticketing/README.md', 'claude/**.md').flatMap((file) =>
      read(file).split('\n').flatMap((line, index) => (/(?<!SQL_PASSWORD=\S+ )docker compose down -v/.test(line) ? [`${file}:${index + 1}`] : [])));
    assert.deepEqual(found, []);
  });
});

for (const app of [
  { folder: 'templates/app', id: 'dotnet-ModeratoApp', database: 'moderatoapp' },
  { folder: 'samples/Ticketing', id: 'dotnet-Ticketing', database: 'ticketing' },
])
  describe(`${app.folder}: start-sql.sh on a Docker host`, () => {
    test('every project shares the user secrets id the script writes to', () =>
      assert.match(read(`${app.folder}/Directory.Build.props`), new RegExp(`<UserSecretsId>${app.id}</UserSecretsId>`)));

    const run = (env = {}, ...args) => {
      const home = mkdtempSync(join(tmpdir(), 'start-sql-'));
      mkdirSync(join(home, 'app/scripts/dev'), { recursive: true });
      mkdirSync(join(home, 'bin'));
      cpSync(join(root, app.folder, 'scripts/dev/start-sql.sh'), join(home, 'app/scripts/dev/start-sql.sh'));
      for (const [tool, body] of [
        ['docker', '[[ "$*" == "compose port sql 1433" ]] && echo 0.0.0.0:14333'],
        ['dotnet', ''],
      ]) {
        writeFileSync(join(home, 'bin', tool), `#!/usr/bin/env bash\necho "${tool} $*" >> "${home}/calls"\n${body}\nexit 0\n`);
        chmodSync(join(home, 'bin', tool), 0o755);
      }
      const start = () => {
        const { MODERATO_TEST_SQL, MODERATO_TEST_SQL_SOURCE, ...rest } = process.env;
        const result = spawnSync('bash', [join(home, 'app/scripts/dev/start-sql.sh'), ...args], { encoding: 'utf8', env: { ...rest, HOME: home, PATH: `${home}/bin:${process.env.PATH}`, ...env } });
        assert.equal(result.status, 0, result.stderr);
        return result.stdout;
      };
      const calls = () => readFileSync(join(home, 'calls'), 'utf8');
      const password = () => readFileSync(join(home, 'app/.env'), 'utf8').match(/^SQL_PASSWORD=(.+)$/m)[1];
      return { home, start, calls, password, clean: () => rmSync(home, { recursive: true }) };
    };
    const skip = existsSync('/opt/mssql/bin/sqlservr') ? 'SQL Server is in this image' : false;

    test('generates the sa password into the git-ignored .env and starts compose', { skip }, () => {
      const app = run();
      app.start();
      assert.match(app.password(), /^[A-Za-z0-9!]{20,}$/);
      assert.equal(statSync(join(app.home, 'app/.env')).mode & 0o077, 0);
      assert.match(app.calls(), /docker compose up -d --wait sql/);
      app.clean();
    });
    test('a second run keeps the password: the data volume was created with it', { skip }, () => {
      const app = run();
      app.start();
      const first = app.password();
      app.start();
      assert.equal(app.password(), first);
      app.clean();
    });
    test('writes one connection string, Default, into the user secrets of the app, with the published port', { skip }, () => {
      const started = run();
      const output = started.start();
      assert.ok(started.calls().includes(`dotnet user-secrets set ConnectionStrings:Default Server=localhost,14333;User ID=sa;Password=${started.password()};Encrypt=True;TrustServerCertificate=True;Database=${app.database} --id ${app.id}`), started.calls());
      assert.equal(started.calls().match(/ConnectionStrings:/g).length, 1);
      assert.match(output, /^export MODERATO_TEST_SQL='Server=localhost,14333;/);
      started.clean();
    });
    test('a supplied MODERATO_TEST_SQL starts nothing; the app uses that server', { skip }, () => {
      const app = run({ MODERATO_TEST_SQL: 'Server=elsewhere' });
      app.start();
      assert.doesNotMatch(app.calls(), /docker/);
      assert.match(app.calls(), /ConnectionStrings:Default Server=elsewhere;Database=/);
      app.clean();
    });
    test('--stop stops the container and keeps its data', { skip }, () => {
      const app = run({}, '--stop');
      app.start();
      assert.match(app.calls(), /docker compose stop sql/);
      app.clean();
    });
  });
