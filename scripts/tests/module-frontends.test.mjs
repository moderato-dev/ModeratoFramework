// ADR-0012: the frontend of a framework module is one npm package in the module's folder: src/dotnet/Modules/<Module>/web/.
// No module has one yet, so a fixture module (Sales) proves that every tool sees it and that .NET does not.
import { test, describe, before, after } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { cpSync, existsSync, globSync, mkdirSync, mkdtempSync, readFileSync, readdirSync, realpathSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { repoRoot, toPosix } from '../lib/paths.mjs';
import { walk } from '../lib/walk.mjs';
import { jsManifests, moderatoPackages } from '../lib/jspackages.mjs';
import { packageIds } from '../lib/package-ids.mjs';
import { misplacedModulePackages } from '../lib/packages.mjs';

const root = join(repoRoot(import.meta.url), '..');
const read = (file) => readFileSync(join(root, file), 'utf8');
const WEB = 'src/dotnet/Modules/Sales/web';
const PROJECT = 'src/dotnet/Modules/Sales/Moderato.Modules.Sales/Moderato.Modules.Sales.csproj';

const files = {
  [`${WEB}/package.json`]: '{\n  "name": "@moderato-dev/module-sales",\n  "version": "0.0.0-dev"\n}\n',
  [`${WEB}/src/index.ts`]: 'export {};\n',
  [`${WEB}/src/locales/en.json`]: '{}\n',
  [`${WEB}/node_modules/vendored/package.json`]: '{ "name": "@moderato-dev/vendored" }\n',
  [`${WEB}/node_modules/vendored/Vendored.cs`]: 'class Vendored;\n',
  [`${WEB}/node_modules/vendored/Moderato.Vendored.csproj`]: '<Project />\n',
  [PROJECT]: '<Project Sdk="Microsoft.NET.Sdk" />\n',
  'src/dotnet/Modules/Sales/Moderato.Modules.Sales/SalesModule.cs': 'class SalesModule;\n',
};

let fixture;
before(() => {
  fixture = realpathSync(mkdtempSync(join(tmpdir(), 'module-frontend-')));
  for (const [file, text] of Object.entries(files)) {
    mkdirSync(join(fixture, dirname(file)), { recursive: true });
    writeFileSync(join(fixture, file), text);
  }
});
after(() => rmSync(fixture, { recursive: true, force: true }));

describe('the npm package of a framework module', () => {
  test('is a workspace package for pnpm (install) and turbo (build, typecheck, lint, test, size)', () => {
    const globs = [...read('pnpm-workspace.yaml').matchAll(/^\s+-\s+(\S+)\s*$/gm)].map(([, glob]) => glob);
    assert.deepEqual(globSync(globs.map((glob) => `${glob}/package.json`), { cwd: fixture }).map(toPosix), [`${WEB}/package.json`]);
  });

  test('is in the format check, with the ignore file at the root so that it applies there too', () => {
    const { scripts } = JSON.parse(read('package.json'));
    for (const script of [scripts.format, scripts['format:check']]) {
      const globs = [...script.matchAll(/"([^"]+)"/g)].map(([, glob]) => glob);
      assert.ok(globSync(globs, { cwd: fixture }).map(toPosix).includes(`${WEB}/src/index.ts`), script);
      assert.doesNotMatch(script, /--ignore-path/);
    }
    assert.ok(existsSync(join(root, '.prettierignore')));
  });

  test('is packed and released with the other packages', () =>
    assert.deepEqual(moderatoPackages(fixture, (manifest) => JSON.parse(readFileSync(join(fixture, manifest), 'utf8'))),
      [{ name: '@moderato-dev/module-sales', version: '0.0.0-dev', dir: WEB }]));

  test('gets the version of the release', () => {
    for (const file of ['scripts/sync-version.mjs', 'scripts/lib']) cpSync(join(root, file), join(fixture, file), { recursive: true });
    mkdirSync(join(fixture, 'claude/plugins'), { recursive: true });
    execFileSync(process.execPath, [join(fixture, 'scripts/sync-version.mjs'), '--set', '1.2.0-preview.3'], { stdio: 'pipe' });
    assert.equal(JSON.parse(readFileSync(join(fixture, WEB, 'package.json'), 'utf8')).version, '1.2.0-preview.3');
  });

  test('may keep its command line entry points in bin/, ignored elsewhere as .NET output', () => {
    const ignored = (file) => {
      try { return execFileSync('git', ['check-ignore', '--no-index', file], { cwd: root, encoding: 'utf8' }).trim() === file; }
      catch (error) {
        if (error.status === 1) return false;
        throw error;
      }
    };
    assert.equal(ignored(`${WEB}/bin/cli.js`), false);
    assert.equal(ignored('src/dotnet/Modules/Sales/Moderato.Modules.Sales/bin/cli.js'), true);
  });
});

describe('.NET ignores the web folder of a module', () => {
  test('a project in node_modules is no package of the repository', () => assert.deepEqual(packageIds(fixture), ['Moderato.Modules.Sales']));

  test('the build and the package take no file from it', () => {
    const repo = join(fixture, 'repo');
    cpSync(join(fixture, 'src/dotnet/Modules/Sales'), join(repo, 'src/dotnet/Modules/Sales'), { recursive: true });
    const link = (file) => symlinkSync(join(root, file), join(repo, file), 'junction');
    for (const entry of readdirSync(join(root, 'src/dotnet')).filter((name) => name !== 'Modules')) link(`src/dotnet/${entry}`);
    for (const file of ['src/dotnet/Modules/Directory.Build.props', 'src/dotnet/Modules/Directory.Build.targets', 'tests', 'claude', 'global.json', 'nuget.config', 'Directory.Packages.props']) link(file);

    const { Items } = JSON.parse(execFileSync('dotnet', ['msbuild', join(repo, PROJECT), '-getItem:Compile,None,Content,EmbeddedResource,AdditionalFiles'], { encoding: 'utf8' }));

    const paths = Object.values(Items).flat().map((item) => toPosix(item.FullPath));
    assert.ok(paths.some((path) => path.endsWith('/SalesModule.cs')), 'the project is read');
    assert.deepEqual(paths.filter((path) => path.includes('/Sales/web/')), []);
  });
});

describe('misplacedModulePackages', () => {
  const web = (module) => `src/dotnet/Modules/${module}/web/package.json`;

  test('accepts the package of a module in the folder of that module, and shared packages in src/web', () =>
    assert.deepEqual(misplacedModulePackages([
      { manifest: web('Audit'), name: '@moderato-dev/module-audit' },
      { manifest: web('UserManagement'), name: '@moderato-dev/module-user-management' },
      { manifest: 'src/web/packages/shell/package.json', name: '@moderato-dev/shell' },
    ]), []));

  test('reports a module package outside its module folder, and another package inside one', () =>
    assert.deepEqual(misplacedModulePackages([
      { manifest: 'src/web/packages/module-audit/package.json', name: '@moderato-dev/module-audit' },
      { manifest: web('Identity'), name: '@moderato-dev/module-audit' },
      { manifest: web('Audit'), name: '@moderato-dev/audit' },
    ]), [
      'src/web/packages/module-audit/package.json: @moderato-dev/module-audit belongs in src/dotnet/Modules/<Module>/web/ of its own module',
      'src/dotnet/Modules/Identity/web/package.json: the frontend of module Identity is named @moderato-dev/module-identity, not @moderato-dev/module-audit',
      'src/dotnet/Modules/Audit/web/package.json: the frontend of module Audit is named @moderato-dev/module-audit, not @moderato-dev/audit',
    ]));
});

describe('the npm packages of this repository', () => {
  const manifests = walk(join(root, 'src'), { skip: ['node_modules', 'fixtures', 'dist', 'bin', 'obj'] })
    .filter((file) => /(^|\/)package\.json$/.test(file)).map((file) => `src/${file}`);

  test('every module package lies in the folder of its module', () =>
    assert.deepEqual(misplacedModulePackages(manifests.map((manifest) => ({ manifest, name: JSON.parse(read(manifest)).name }))), []));

  test('generating the client also formats the API document that the .NET test writes (#272)', () => {
    for (const manifest of manifests.filter((file) => file.startsWith('src/dotnet/Modules/'))) {
      const { generate } = JSON.parse(read(manifest)).scripts;
      const [, document] = /--input (\S+)/.exec(generate) ?? [];
      assert.ok(document && generate.startsWith(`prettier --write ${document} && `), manifest);
    }
  });

  test('every package under src is in the workspace', () => assert.deepEqual(manifests, jsManifests(root).sort()));
});
