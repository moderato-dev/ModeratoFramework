#!/usr/bin/env node
// Every story of every UI package and of the sign-in pages in the browser container of CI, light and dark: axe and the approved screenshots (ADR-0060).
//   node scripts/story-tests.mjs            compare; a changed look leaves old, new and difference in <package>/test-results/stories/
//   node scripts/story-tests.mjs --update   make the images again: look at them and commit
// Needs Docker. Only the browser runs in the container, so every machine makes the same images.
import { execFileSync, spawnSync } from 'node:child_process';
import { copyFileSync, globSync, readFileSync, realpathSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { repoRoot } from './lib/paths.mjs';
import { imagePath } from './lib/story-tests.mjs';

const root = repoRoot(import.meta.url);
const update = process.argv.includes('--update');
const isWindows = process.platform === 'win32';
const docker = (...args) => execFileSync('docker', args, { encoding: 'utf8' }).trim();
const inPackages = (pattern) => globSync(`src/web/packages/{ui-*,account}/${pattern}`, { cwd: root }).map((file) => file.replaceAll('\\', '/'));

const runner = realpathSync(join(root, 'src/web/packages/ui-story-tests/node_modules/playwright'));
const core = realpathSync(join(runner, '..', 'playwright-core'));
const { version } = JSON.parse(readFileSync(join(core, 'package.json'), 'utf8'));

for (const old of inPackages(update ? '{test-results/stories,screenshots}' : 'test-results/stories')) rmSync(join(root, old), { recursive: true });

const container = docker('run', '--detach', '--rm', '--init', '--ipc=host', '--platform', 'linux/amd64', '--publish', '127.0.0.1::3000',
  '--volume', `${core}:/playwright:ro`, `mcr.microsoft.com/playwright:v${version}-noble`,
  'node', '/playwright/cli.js', 'run-server', '--host', '0.0.0.0', '--port', '3000');
let status = 1;
try {
  const address = docker('port', container, '3000/tcp').split('\n')[0];
  await untilReady(`http://${address}`);
  const env = { ...process.env, STORY_BROWSER: `ws://${address}/`, STORY_SCREENSHOTS: update ? 'update' : 'compare' };
  status = spawnSync(isWindows ? 'pnpm.cmd' : 'pnpm', ['exec', 'turbo', 'run', 'test:stories', '--concurrency=1'], { cwd: root, env, stdio: 'inherit', shell: isWindows }).status ?? 1;
} finally {
  docker('stop', '--time', '1', container);
}
for (const actual of inPackages('test-results/stories/**/*-actual.png'))
  copyFileSync(join(root, imagePath(actual)), join(root, actual.replace(/-actual\.png$/, '-reference.png')));
process.exit(status);

async function untilReady(url) {
  for (let attempt = 0; attempt < 60; attempt++) {
    if (await fetch(url).then(() => true, () => false)) return;
    await sleep(500);
  }
  throw new Error(`The browser container does not answer: docker logs ${container}`);
}
