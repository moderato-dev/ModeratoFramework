// #28: every DI registration on IServiceCollection, IHostApplicationBuilder, WebApplicationBuilder or IHostBuilder is named Add* (Replace* swaps one),
// like the native AddDbContext / AddAuthentication. Map* and Use* on the built app and the endpoints stay native.
// Reads the real public API (src/dotnet/*/PublicAPI.Shipped.txt and PublicAPI.Unshipped.txt) and, for generic
// `this TBuilder` extensions whose constraint those files drop, the source (src/dotnet/**/*.cs).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { walk } from '../lib/walk.mjs';
import { registrationNameViolation, genericRegistrationViolations } from '../lib/packages.mjs';

const dir = join(repoRoot(import.meta.url), '..', 'src', 'dotnet');
const lines = readdirSync(dir).flatMap((name) => ['PublicAPI.Shipped.txt', 'PublicAPI.Unshipped.txt']
  .map((file) => join(dir, name, file))
  .filter((path) => existsSync(path))
  .flatMap((path) => readFileSync(path, 'utf8').split(/\r?\n/)));
const sources = walk(dir, { skip: ['bin', 'obj'] }).filter((file) => file.endsWith('.cs'))
  .map((file) => [`src/dotnet/${file}`, readFileSync(join(dir, file), 'utf8')]);

test('the public API of the packages is read', () => assert.ok(lines.some((line) => line.includes('.AddModeratoJobs(this ')), 'src/dotnet/*/PublicAPI.*.txt read'));

test('the package sources are read', () => assert.ok(sources.some(([, text]) => text.includes('AddModeratoServiceDefaults<TBuilder>')), 'src/dotnet/**/*.cs read'));

test('every package registration is named Add*', () => assert.deepEqual(lines.map(registrationNameViolation).filter(Boolean), []));

test('every generic package registration constrained to a host builder is named Add*', () =>
  assert.deepEqual(sources.flatMap(([file, text]) => genericRegistrationViolations(text, file)), []));
