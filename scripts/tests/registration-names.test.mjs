// #28: every DI registration on IServiceCollection, IHostApplicationBuilder, WebApplicationBuilder or IHostBuilder is named Add*,
// like the native AddDbContext / AddAuthentication. Map* and Use* on the built app and the endpoints stay native.
// Reads the real public API: src/dotnet/*/PublicAPI.Shipped.txt and PublicAPI.Unshipped.txt.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { registrationNameViolation } from '../lib/packages.mjs';

const dir = join(repoRoot(import.meta.url), '..', 'src', 'dotnet');
const lines = readdirSync(dir).flatMap((name) => ['PublicAPI.Shipped.txt', 'PublicAPI.Unshipped.txt']
  .map((file) => join(dir, name, file))
  .filter((path) => existsSync(path))
  .flatMap((path) => readFileSync(path, 'utf8').split(/\r?\n/)));

test('the public API of the packages is read', () => assert.ok(lines.some((line) => line.includes('.AddModeratoJobs(this ')), 'src/dotnet/*/PublicAPI.*.txt read'));

test('every package registration is named Add*', () => assert.deepEqual(lines.map(registrationNameViolation).filter(Boolean), []));
