import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { affectedJobs, ALL_JOBS } from '../lib/ci-changes.mjs';

const none = Object.fromEntries(ALL_JOBS.map((job) => [job, false]));
const only = (...jobs) => ({ ...none, ...Object.fromEntries(jobs.map((job) => [job, true])) });

describe('affectedJobs picks the CI jobs a pull request needs from its changed files', () => {
  test('docs only (ADRs, guides, root markdown) runs no build job', () =>
    assert.deepEqual(affectedJobs(['docs/adr/0006-x.md', 'docs/MAINTAINING.md', 'README.md']), none));
  test('a skill outside the package references runs no build job', () =>
    assert.deepEqual(affectedJobs(['claude/plugins/moderato-react/skills/forms/SKILL.md']), none));
  test('the release scripts run no build job (their node tests run in checks)', () =>
    assert.deepEqual(affectedJobs(['scripts/release.mjs', 'scripts/lib/release.mjs', '.github/workflows/release.yml']), none));
  test('a package reference (read by the .NET tests, packed as the package README) runs the .NET job with pack-smoke', () =>
    assert.deepEqual(affectedJobs(['claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Analyzers.md']), only('dotnet', 'pack')));
  test('a package the templates reference directly also runs template-smoke', () => {
    assert.deepEqual(affectedJobs(['src/dotnet/Layers/Moderato.Layer.Domain/Moderato.Layer.Domain.csproj']), only('dotnet', 'pack', 'template'));
    assert.deepEqual(affectedJobs(['src/dotnet/Modules/Audit/Moderato.Modules.Audit/AuditModule.cs']), only('dotnet', 'pack', 'template'));
    assert.deepEqual(affectedJobs(['src/dotnet/Modules/Identity/Moderato.Modules.Identity/Infrastructure/IdentityModuleDbContext.cs']), only('dotnet', 'pack', 'template'));
  });
  test('the tests of a framework module, beside its code, run only the .NET job', () =>
    assert.deepEqual(affectedJobs(['src/dotnet/Modules/Audit/Moderato.Modules.Audit.Tests/AddingTheAuditModule.cs']), only('dotnet')));
  test('a JS package change runs the frontend job and E2E-fast, not the .NET job', () =>
    assert.deepEqual(affectedJobs(['src/web/packages/ui/src/Button.tsx']), only('frontend', 'e2e')));
  test('a UI package also runs the story checks in a real browser (ADR-0060)', () => {
    for (const file of ['src/web/packages/ui-tailwind/src/styles/theme.css', 'src/web/packages/ui-contracts/src/actions/Button/Button.stories.tsx', 'src/web/packages/ui-markdown/package.json', 'src/web/packages/account/src/components/PasswordStep.tsx'])
      assert.deepEqual(affectedJobs([file]), only('frontend', 'e2e', 'stories'), file);
  });
  test('the script that starts the browser container runs only the story checks', () =>
    assert.deepEqual(affectedJobs(['scripts/story-tests.mjs']), only('stories')));
  test('the documentation site is built with the story checks (ADR-0016)', () => {
    for (const file of ['docs-site/home/index.html', 'scripts/docs-site.mjs', '.github/workflows/docs-site.yml']) assert.deepEqual(affectedJobs([file]), only('stories'), file);
    assert.deepEqual(affectedJobs(['src/web/packages/storybook-tailwind/.storybook/main.ts']), only('frontend', 'e2e', 'stories'));
  });
  test('the frontend of a framework module runs the same jobs as a shared JS package, not the .NET, pack or template job', () =>
    assert.deepEqual(affectedJobs(['src/dotnet/Modules/Audit/web/src/index.ts', 'src/dotnet/Modules/Audit/web/package.json']), only('frontend', 'e2e')));
  test('the format check ignore file, at the root, runs the frontend job only', () =>
    assert.deepEqual(affectedJobs(['.prettierignore']), only('frontend')));
  test('the feature generator also runs template-smoke', () =>
    assert.deepEqual(affectedJobs(['src/web/packages/generators/src/index.ts']), only('frontend', 'template', 'e2e')));
  test('the shared localization contract runs both the .NET and the frontend job', () =>
    assert.deepEqual(affectedJobs(['tests/Shared/LocalizationContract/icu-formatting.json']), only('dotnet', 'frontend')));
  test('a package change runs the .NET job with pack-smoke', () =>
    assert.deepEqual(affectedJobs(['src/dotnet/Core/Moderato.Results/Result.cs']), only('dotnet', 'pack')));
  test('the start CLI runs cli-smoke with the .NET job and pack-smoke, not template-smoke', () =>
    assert.deepEqual(affectedJobs(['src/dotnet/Tooling/Moderato.Cli/CliApp.cs']), only('dotnet', 'pack', 'cli')));
  test('the CLI smoke script runs only cli-smoke', () =>
    assert.deepEqual(affectedJobs(['scripts/cli-smoke.mjs']), only('cli')));
  test('the app template files the CLI reads or edits also run cli-smoke', () => {
    for (const file of ['templates/app/.template.config/template.json', 'templates/app/CLAUDE.md', 'templates/app/.claude/settings.json'])
      assert.deepEqual(affectedJobs([file]), only('dotnet', 'template', 'e2e', 'cli'), file);
  });
  test('the shared JS pack helper also runs cli-smoke', () =>
    assert.ok(affectedJobs(['scripts/lib/jspackages.mjs']).cli));
  test('another app template file leaves cli-smoke to the nightly run', () =>
    assert.deepEqual(affectedJobs(['templates/app/src/ModeratoApp.Host/Program.cs']), only('dotnet', 'template', 'e2e')));
  test('an SDK change also runs template-smoke', () =>
    assert.deepEqual(affectedJobs(['src/dotnet/Tooling/Moderato.Sdk/Sdk/Sdk.props']), only('dotnet', 'pack', 'template')));
  test('a template change runs the .NET job, template-smoke and E2E-fast', () =>
    assert.deepEqual(affectedJobs(['templates/moderato-app/Program.cs']), only('dotnet', 'template', 'e2e')));
  test('the BFF runs E2E-fast and template-smoke with the .NET job and pack-smoke', () =>
    assert.deepEqual(affectedJobs(['src/dotnet/AspNetCore/Moderato.AspNetCore.Bff/Bff.cs']), only('dotnet', 'pack', 'template', 'e2e')));
  test('a Ticketing module API runs only E2E-fast (the sample is not in Moderato.slnx)', () =>
    assert.deepEqual(affectedJobs(['samples/Ticketing/src/Catalog/Catalog.Api/Endpoints.cs']), only('e2e')));
  test('a Ticketing web app, feature package or end-to-end test runs only E2E-fast', () =>
    assert.deepEqual(
      affectedJobs(['samples/Ticketing/src/web/app/src/main.tsx', 'samples/Ticketing/src/web/features/booking/src/index.ts', 'samples/Ticketing/src/web/e2e/tests/booking.spec.ts']),
      only('e2e'),
    ));
  test('a script test runs no build job (the always-on checks run it)', () =>
    assert.deepEqual(affectedJobs(['scripts/tests/walk.test.mjs', 'scripts/docs-check.mjs']), none));
  test('an unknown root file runs the .NET job (unknown counts as affecting the build)', () =>
    assert.deepEqual(affectedJobs(['Directory.Build.rsp']), only('dotnet')));
  test('the PR gate workflow or the change detection itself runs every job', () => {
    assert.deepEqual(affectedJobs(['.github/workflows/ci.yml']), only(...ALL_JOBS));
    assert.deepEqual(affectedJobs(['scripts/lib/ci-changes.mjs']), only(...ALL_JOBS));
  });
  test('the jobs of several files add up', () =>
    assert.deepEqual(affectedJobs(['docs/README.md', 'src/web/playground/main.tsx', 'tests/Moderato.Results.Tests/X.cs']), only('dotnet', 'frontend', 'e2e')));
});

describe('scripts/ci/changes.mjs writes the job outputs', () => {
  test('outside a pull request (on demand) every job runs', () => {
    const script = join(repoRoot(new URL('../x.mjs', import.meta.url).href), 'scripts', 'ci', 'changes.mjs');
    const env = { ...process.env, GITHUB_EVENT_NAME: 'workflow_dispatch' };
    const out = execFileSync(process.execPath, [script], { encoding: 'utf8', env, stdio: ['ignore', 'pipe', 'ignore'] });
    assert.equal(out, ALL_JOBS.map((job) => `${job}=true\n`).join(''));
  });
  test('a file moved out of a package counts at its old path too (no rename detection)', () => {
    const script = join(repoRoot(new URL('../x.mjs', import.meta.url).href), 'scripts', 'ci', 'changes.mjs');
    const repo = mkdtempSync(join(tmpdir(), 'ci-changes-'));
    try {
      const git = (...args) => execFileSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@t', ...args], { cwd: repo, stdio: 'pipe' });
      const write = (rel) => { mkdirSync(join(repo, dirname(rel)), { recursive: true }); writeFileSync(join(repo, rel), 'same content\n'.repeat(20)); };
      git('init', '-q');
      write('src/dotnet/Core/Moderato.Results/Notes.cs');
      git('add', '-A'); git('commit', '-qm', 'base');
      mkdirSync(join(repo, 'docs'));
      git('mv', 'src/dotnet/Core/Moderato.Results/Notes.cs', 'docs/Notes.cs');
      git('commit', '-qm', 'move');
      const env = { ...process.env, GITHUB_EVENT_NAME: 'pull_request' };
      const out = execFileSync(process.execPath, [script], { cwd: repo, encoding: 'utf8', env, stdio: ['ignore', 'pipe', 'ignore'] });
      assert.match(out, /^dotnet=true$/m);
      assert.match(out, /^pack=true$/m);
    } finally { rmSync(repo, { recursive: true, force: true }); }
  });
});

describe('workflows guard the Actions minutes (Free plan, #133)', () => {
  const dir = join(repoRoot(new URL('../x.mjs', import.meta.url).href), '.github', 'workflows');
  const workflows = readdirSync(dir).filter((f) => f.endsWith('.yml')).map((f) => [f, readFileSync(join(dir, f), 'utf8')]);

  test('release.yml queues releases instead of cancelling one halfway (a half-published version cannot be reused)', () => {
    const release = workflows.find(([file]) => file === 'release.yml')[1];
    assert.match(release, /^concurrency:\n {2}group: release\n {2}cancel-in-progress: false(?: #.*)?$/m);
  });

  test('docs-site.yml queues too: one site for all versions, and a deployment is never stopped halfway', () => {
    const site = workflows.find(([file]) => file === 'docs-site.yml')[1];
    assert.match(site, /^concurrency:\n {2}group: docs-site\n {2}cancel-in-progress: false(?: #.*)?$/m);
  });

  for (const [file, text] of workflows) {
    if (!['release.yml', 'docs-site.yml'].includes(file)) test(`${file} cancels a superseded run of the same workflow and ref`, () => {
      // A called workflow (e2e-fast.yml) names its group: `github.workflow` is the caller's name there.
      assert.match(text, /^concurrency:\n {2}group: (?:\$\{\{ github\.workflow \}\}|[a-z0-9-]+)-\$\{\{ github\.(?:event\.pull_request\.number \|\| github\.)?ref \}\}$/m);
      assert.match(text, /^\s+cancel-in-progress: true(?: #.*)?$/m);
    });
    test(`${file} gives every NuGet cache its own key prefix (jobs restore different package sets)`, () => {
      const prefixes = [...text.matchAll(/^\s+key: (nuget-[a-z0-9-]+)-\$\{\{ runner\.os \}\}/gm)].map((m) => m[1]);
      assert.equal(prefixes.length, (text.match(/path: ~\/\.nuget\/packages/g) ?? []).length);
      assert.equal(new Set(prefixes).size, prefixes.length);
      assert.ok(!prefixes.includes('nuget'), 'a bare nuget- prefix is shared by every job');
    });
    test(`${file} has a timeout on every job that runs on a runner`, () =>
      assert.equal((text.match(/^\s+timeout-minutes: \d+/gm) ?? []).length, (text.match(/^\s+runs-on: /gm) ?? []).length));
    test(`${file} never runs on a push`, () => assert.doesNotMatch(text, /^ {2}push:/m));
  }
});
