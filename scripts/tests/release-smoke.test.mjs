import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { normalizeEol } from '../lib/frontmatter.mjs';
import { repoRoot } from '../lib/paths.mjs';
import { consumerNpmrc, consumerNugetConfig, throwawayNugetConfig, verdaccioConfig } from '../lib/release-smoke.mjs';

const root = join(repoRoot(import.meta.url), '..');
const read = (file) => normalizeEol(readFileSync(join(root, file), 'utf8'));

describe('the release gate publishes nothing unless a fresh consumer works (#203)', () => {
  const workflow = read('.github/workflows/release.yml');
  const job = (name) => workflow.split(/\n(?=  [a-z-]+:\n)/).find((j) => j.startsWith(`  ${name}:`));

  test('publish waits for the consumer smoke, which waits for the pack', () => {
    assert.match(job('publish'), /needs: \[[^\]]*\bconsumer-smoke\b/);
    assert.match(job('consumer-smoke'), /needs: \[[^\]]*\bpack\b/);
  });
  test('the consumer smoke runs on the packed artifacts, not on a repo build', () => {
    const gate = job('consumer-smoke');
    assert.match(gate, /name: release\n\s+path: release/);
    assert.match(gate, /node scripts\/release-smoke\.mjs release "\$VERSION"/);
    assert.doesNotMatch(gate, /pnpm install --frozen-lockfile|pack-local/);
  });
});

describe('release.yml is valid YAML (#203)', () => {
  test('no unquoted step name contains ": " (a plain scalar cannot)', () => {
    const bad = read('.github/workflows/release.yml').split('\n').filter((l) => /^\s*(- )?name: [^'"|>\s][^\n]*: /.test(l));
    assert.deepEqual(bad, []);
  });
});

describe('the consumer of the gate', () => {
  test('the registry serves @moderato-dev/* only from what was published and proxies the rest', () => {
    const config = verdaccioConfig('/tmp/store');
    assert.match(config, /'@moderato-dev\/\*':\n {4}access: \$all\n {4}publish: \$anonymous\n(?! {4}proxy)/);
    assert.match(config, /'\*\*':\n {4}access: \$all\n {4}proxy: npmjs/);
  });
  test('NuGet knows the packed folder and nuget.org only', () => {
    const config = throwawayNugetConfig('/r/nuget');
    assert.deepEqual([...config.matchAll(/<add key="([^"]+)" value="([^"]+)"/g)].map((m) => [m[1], m[2]]), [['moderato', '/r/nuget'], ['nuget.org', 'https://api.nuget.org/v3/index.json']]);
  });
  test('the generated app keeps its config except the Moderato feed and the GitHub token', () => {
    // What the template generates without the local-feed option.
    const generated = read('templates/app/nuget.config').replace(/<!--#if \(hasLocalFeed\)-->[\s\S]*?<!--#else-->/g, '').replace(/<!--#endif-->\n?/g, '');
    const config = consumerNugetConfig(generated, '/r/nuget');
    assert.match(config, /<add key="moderato" value="\/r\/nuget" \/>/);
    assert.doesNotMatch(config, /packageSourceCredentials|nuget\.pkg\.github\.com/);
    assert.match(config, /packageSourceMapping/);
  });
  test('the generated .npmrc points @moderato-dev at the registry and drops the token line', () => {
    const generated = '# c\nsave-exact=true\n@moderato-dev:registry=https://npm.pkg.github.com\n//npm.pkg.github.com/:_authToken=${MODERATO_PACKAGES_TOKEN}\n';
    assert.equal(consumerNpmrc(generated, 'http://127.0.0.1:4873/'), '# c\nsave-exact=true\n@moderato-dev:registry=http://127.0.0.1:4873/\n');
  });
});
