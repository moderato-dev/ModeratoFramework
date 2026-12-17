import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { sqlContainerRunArgs, publishedPort, testSqlConnectionString, SQL_MEMORY_MB } from '../lib/test-sql.mjs';

describe('sqlContainerRunArgs', () => {
  const args = sqlContainerRunArgs({ name: 'moderato-test-sql-1' });
  test('caps the container memory, so SQL Server does not size itself to the whole host (#114)', () =>
    assert.equal(args[args.indexOf('--memory') + 1], `${SQL_MEMORY_MB}m`));
  test('publishes 1433 on a random loopback port, so it never collides with another SQL Server', () =>
    assert.equal(args[args.indexOf('-p') + 1], '127.0.0.1::1433'));
  test('runs detached under the given name, labelled so leftovers can be found', () => {
    assert.deepEqual(args.slice(0, 4), ['run', '-d', '--name', 'moderato-test-sql-1']);
    assert.equal(args[args.indexOf('--label') + 1], 'moderato-test-sql');
  });
  test('takes the sa password from the environment, never from argv', () => {
    assert.ok(args.includes('MSSQL_SA_PASSWORD'));
    assert.ok(!args.some((arg) => arg.startsWith('MSSQL_SA_PASSWORD=')));
  });
});

describe('publishedPort', () => {
  test('reads the host port from `docker port`', () => assert.equal(publishedPort('127.0.0.1:32768\n'), 32768));
  test('fails loudly when nothing is published', () => assert.throws(() => publishedPort(''), /port/));
});

describe('testSqlConnectionString', () => {
  test('is a server-level connection string for MODERATO_TEST_SQL', () =>
    assert.equal(testSqlConnectionString(32768, 'Secret1!'), 'Server=127.0.0.1,32768;User ID=sa;Password=Secret1!;Encrypt=True;TrustServerCertificate=True'));
});
