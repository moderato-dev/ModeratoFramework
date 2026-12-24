// ADR-0012: every framework module lies in its own folder, tests included: src/dotnet/Modules/<Module>/<Project>/.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { walk } from '../lib/walk.mjs';
import { misplacedModuleProjects } from '../lib/packages.mjs';

const root = join(repoRoot(import.meta.url), '..');
const projects = ['src/dotnet', 'tests'].flatMap((dir) => walk(join(root, dir), { skip: ['bin', 'obj', 'node_modules'] }).map((file) => `${dir}/${file}`))
  .filter((file) => file.endsWith('.csproj'));
const inSolution = [...readFileSync(join(root, 'Moderato.slnx'), 'utf8').matchAll(/<Project Path="([^"]+)"/g)].map(([, path]) => path);

test('the module projects are read', () => assert.ok(projects.some((file) => file.endsWith('/Moderato.Modules.Audit.Tests.csproj'))));

test('every framework module project and its tests lie in the folder of the module', () => assert.deepEqual(misplacedModuleProjects(projects), []));

test('every framework module project is in the solution', () =>
  assert.deepEqual(projects.filter((file) => /\/Moderato\.Modules\.[^/]+\.csproj$/.test(file) && !inSolution.includes(file)), []));

// A test project beside the package it tests still builds as a test (tests/Directory.Build.*) and never becomes a package.
const properties = (project) => JSON.parse(execFileSync('dotnet', ['msbuild', join(root, project), '-getProperty:OutputType,IsPackable,IsPublishable,ModeratoPublicApi'], { encoding: 'utf8' })).Properties;

test('a module test project has the test build settings: an executable, never packed or published', () => {
  const { OutputType, IsPackable, IsPublishable, ModeratoPublicApi } = properties('src/dotnet/Modules/Audit/Moderato.Modules.Audit.Tests/Moderato.Modules.Audit.Tests.csproj');
  assert.deepEqual({ OutputType, IsPackable, IsPublishable, ModeratoPublicApi }, { OutputType: 'Exe', IsPackable: 'false', IsPublishable: 'false', ModeratoPublicApi: '' });
});

test('a module package beside it is a packed library that tracks its public API', () => {
  const { OutputType, IsPackable, ModeratoPublicApi } = properties('src/dotnet/Modules/Audit/Moderato.Modules.Audit/Moderato.Modules.Audit.csproj');
  assert.deepEqual({ OutputType, IsPackable, ModeratoPublicApi }, { OutputType: 'Library', IsPackable: 'true', ModeratoPublicApi: 'true' });
});
