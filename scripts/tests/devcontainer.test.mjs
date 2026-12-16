import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';

// Issue #13 / ADR-0017: one versioned base image; every repo's devcontainer is a thin FROM of it.
const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const read = (file) => readFileSync(join(root, file), 'utf8');
const { version } = JSON.parse(read('version.json'));
const image = 'ghcr.io/moderato-dev/moderato-devcontainer';
const fromLines = (dockerfile) => dockerfile.split(/\r?\n/).filter((l) => /^FROM\s/i.test(l));
const jsonc = (text) => JSON.parse(text.replace(/^\s*\/\/.*$/gm, ''));

describe('devcontainer base image', () => {
  const base = read('src/devcontainer/Dockerfile');
  const label = base.match(/^LABEL devcontainer\.metadata='(.+)'/m);

  test('carries the shared editor settings in its devcontainer.metadata label', () => {
    assert.ok(label, 'LABEL devcontainer.metadata missing');
    const [meta] = JSON.parse(label[1]);
    assert.equal(meta.remoteUser, 'dev');
    assert.ok(meta.postCreateCommand);
    assert.ok(meta.customizations.vscode.extensions.includes('ms-dotnettools.csdevkit'));
  });
  test('shares one NuGet volume and one pnpm store volume across all Moderato apps', () => {
    const [meta] = JSON.parse(label[1]);
    assert.deepEqual(meta.mounts.map((m) => m.source).sort(), ['moderato-nuget', 'moderato-pnpm-store']);
  });
  test('keeps the SQL Server architecture fallback for the classic builder', () =>
    assert.match(base, /\$\{TARGETARCH:-\$\(dpkg --print-architecture\)\}/));
});

describe('repo devcontainers are thin', () => {
  const cases = [
    ['.devcontainer', version],
    ['templates/app/.devcontainer', 'MODERATO_VERSION'],
    ['samples/Ticketing/.devcontainer', null],
  ];
  for (const [dir, tag] of cases) {
    test(`${dir} only builds FROM the base image${tag ? ` at ${tag}` : ''}`, () => {
      const [from, ...more] = fromLines(read(`${dir}/Dockerfile`));
      assert.equal(more.length, 0);
      assert.match(from, new RegExp(`^FROM ${image.replace(/[./]/g, '\\$&')}:${tag ?? '\\d+\\.\\d+\\.\\d+'}$`));
    });
    test(`${dir}/devcontainer.json keeps only the name, the build and per-project volumes`, () => {
      const config = jsonc(read(`${dir}/devcontainer.json`));
      assert.deepEqual(Object.keys(config).sort(), ['build', 'mounts', 'name']);
      const targets = config.mounts.map((m) => m.target);
      assert.ok(targets.includes('/home/dev/.moderato/artifacts'), 'build output on a per-project volume');
      assert.ok(config.mounts.every((m) => m.source.includes('${devcontainerId}')), 'per-project volumes are never shared');
    });
  }
});
