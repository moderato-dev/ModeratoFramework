// One SQL Server container for a whole script run (template-smoke): every `dotnet test` stage reuses it through MODERATO_TEST_SQL
// instead of starting its own Testcontainers SQL Server (#114). Same image and memory cap as Moderato.Testing.Integration.
import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';

export const SQL_IMAGE = 'mcr.microsoft.com/mssql/server:2025-latest';
/** SQL Server sizes itself to 80 % of the memory it sees; 2 GiB is its minimum and keeps parallel builds alive. */
export const SQL_MEMORY_MB = 2048;
const ATTEMPTS = 3;
const READY_TIMEOUT_MS = 180_000;

export function sqlContainerRunArgs({ name, password }) {
  return ['run', '-d', '--name', name, '--memory', `${SQL_MEMORY_MB}m`, '-e', 'ACCEPT_EULA=Y', '-e', `MSSQL_SA_PASSWORD=${password}`,
    '-p', '127.0.0.1::1433', SQL_IMAGE];
}

export function publishedPort(dockerPortOutput) {
  const port = Number(/:(\d+)\s*$/m.exec(dockerPortOutput)?.[1]);
  if (!port) throw new Error(`docker port published no host port: '${dockerPortOutput.trim()}'`);
  return port;
}

export const testSqlConnectionString = (port, password) =>
  `Server=127.0.0.1,${port};User ID=sa;Password=${password};Encrypt=True;TrustServerCertificate=True`;

const docker = (args) => spawnSync('docker', args, { encoding: 'utf8' });
const pause = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);

/**
 * Starts the container and waits until sa can query; a container that exits at start (memory pressure) is replaced, up to 3 times.
 * @returns {{ connectionString: string, stop: () => void }}
 */
export function startTestSqlServer({ log = console.log } = {}) {
  let lastError = '';
  for (let attempt = 1; attempt <= ATTEMPTS; attempt++) {
    const name = `moderato-test-sql-${process.pid}-${attempt}`;
    const password = `Mo${randomBytes(18).toString('base64url').replace(/[-_]/g, 'x')}9!`;
    const stop = () => docker(['rm', '-f', '-v', name]);
    const run = docker(sqlContainerRunArgs({ name, password }));
    if (run.status !== 0) throw new Error(`docker run failed: ${run.stderr.trim()}`);
    const deadline = Date.now() + READY_TIMEOUT_MS;
    while (Date.now() < deadline) {
      if (docker(['inspect', '-f', '{{.State.Running}}', name]).stdout.trim() !== 'true') break;
      const query = docker(['exec', name, '/opt/mssql-tools18/bin/sqlcmd', '-S', 'localhost', '-U', 'sa', '-P', password, '-C', '-b', '-l', '2', '-Q', 'SELECT 1']);
      if (query.status === 0) return { connectionString: testSqlConnectionString(publishedPort(docker(['port', name, '1433']).stdout), password), stop };
      pause(2000);
    }
    const logs = docker(['logs', '--tail', '15', name]);
    lastError = `${logs.stdout}${logs.stderr}`;
    stop();
    log(`   SQL Server container did not get ready (attempt ${attempt} of ${ATTEMPTS})`);
  }
  throw new Error(`SQL Server container did not start in ${ATTEMPTS} attempts (memory pressure? set MODERATO_TEST_SQL instead). Last log:\n${lastError}`);
}
