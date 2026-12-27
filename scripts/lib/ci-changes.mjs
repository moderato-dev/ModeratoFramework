// Which CI jobs a pull request needs, from its changed files (#133: Actions minutes on the Free plan).
// A tiny glob list instead of a paths-filter action (ADR-0006, minimal dependencies); `ci.yml` skips a job through its `if`,
// so the aggregating PR gate still reports. Unknown files count as affecting the .NET build: a miss costs minutes, not a gap.

export const ALL_JOBS = ['dotnet', 'frontend', 'pack', 'template', 'e2e', 'cli', 'stories'];

// The PR gate and its change detection prove themselves: they run every job.
const EVERYTHING = ['.github/workflows/ci.yml', '.github/workflows/e2e-fast.yml', 'scripts/ci/**', 'scripts/lib/ci-changes.mjs'];

// The frontend of a framework module lies in its module folder (ADR-0012): the jobs of src/web, none of .NET.
const MODULE_WEB = 'src/dotnet/Modules/*/web/**';

// Files no .NET build or test reads (checked: the tests read only the package references under claude/).
const NOT_DOTNET = [
  'docs/**', '*.md', 'LICENSE', 'cliff.toml',
  'claude/**', '!claude/plugins/moderato-dotnet/skills/packages/references/**',
  'src/web/**', MODULE_WEB, 'package.json', 'pnpm-lock.yaml', 'pnpm-workspace.yaml', 'turbo.json', '.npmrc', '.prettierignore',
  'samples/**', 'src/devcontainer/**', '.devcontainer/**',
  '.github/ISSUE_TEMPLATE/**', '.github/dependabot.yml', '.github/workflows/**',
  'scripts/tests/**', 'scripts/dev/**',
  'scripts/docs-check.mjs', 'scripts/build-llms-txt.mjs', 'scripts/snippets.mjs', 'scripts/component-docs.mjs', 'scripts/evals.mjs', 'scripts/sync-version.mjs', 'scripts/new-package.mjs', 'scripts/cli-smoke.mjs', 'scripts/story-tests.mjs', 'scripts/lib/story-tests.mjs',
  'docs-site/**', 'scripts/docs-site.mjs', 'scripts/lib/docs-site.mjs',
  'scripts/release.mjs', 'scripts/lib/release.mjs',
];

const FRONTEND = ['src/web/**', MODULE_WEB, 'tests/Shared/**', 'package.json', 'pnpm-lock.yaml', 'pnpm-workspace.yaml', 'turbo.json', '.npmrc', '.prettierignore'];

// The tests of a framework module lie beside its packages (ADR-0012): not packed.
const MODULE_TESTS = '!src/dotnet/Modules/*/*.Tests/**';

const PACK = [
  'src/dotnet/**', MODULE_TESTS, `!${MODULE_WEB}`, 'claude/plugins/moderato-dotnet/skills/packages/references/**', 'tests/PackSmoke/**', 'Directory.Packages.props', 'global.json', 'nuget.config', 'version.json',
  'scripts/pack-local.mjs', 'scripts/pack-smoke.mjs', 'scripts/lib/nuget.mjs',
];

const TEMPLATE = [
  'templates/**', 'src/dotnet/Tooling/Moderato.Sdk/**', 'src/dotnet/Tooling/Moderato.Templates/**', 'src/web/packages/generators/**',
  // Packages the templates reference directly; a change deeper in their dependencies is caught by the nightly template-smoke.
  'src/dotnet/Layers/**', 'src/dotnet/AspNetCore/Moderato.AspNetCore.Bff/**', 'src/dotnet/Core/Moderato.Http/**', 'src/dotnet/Modules/Jobs/Moderato.Jobs.Hangfire/**',
  'src/dotnet/Modules/Messaging/Moderato.Messaging.AzureServiceBus/**', 'src/dotnet/Core/Moderato.Migrations/**', 'src/dotnet/Modules/*/Moderato.Modules.*/**', MODULE_TESTS, `!${MODULE_WEB}`, 'src/dotnet/Tooling/Moderato.Testing/**',
  'src/dotnet/Directory.Build.*', 'Directory.Packages.props', 'global.json', 'version.json',
  'scripts/template-smoke.mjs', 'scripts/pack-local.mjs', 'scripts/pack-local-js.mjs', 'scripts/lib/templates.mjs', 'scripts/lib/nuget.mjs', 'scripts/lib/test-sql.mjs',
];

// cli-smoke: the start CLI (#147) and the app template files it reads or edits; any other template change: nightly.
const CLI = [
  'src/dotnet/Tooling/Moderato.Cli/**', 'scripts/cli-smoke.mjs', 'scripts/lib/pack-inputs.mjs', 'scripts/lib/nuget.mjs', 'scripts/lib/paths.mjs',
  'scripts/pack-local*.mjs', 'scripts/lib/jspackages.mjs', 'version.json', 'global.json',
  'templates/app/.template.config/**', 'templates/app/CLAUDE.md', 'templates/app/.claude/**',
];

// E2E-fast: the frontend, a module's API, the sign-in or the templates.
const E2E = [
  'src/web/**', MODULE_WEB, 'src/dotnet/AspNetCore/Moderato.AspNetCore.Bff/**', 'src/dotnet/Tooling/Moderato.Testing.Integration/FakeOidc/**', 'templates/**',
  'samples/Ticketing/src/web/**',
  'samples/Ticketing/src/*/*.Api/**', 'samples/Ticketing/src/Ticketing.Host/**', 'samples/Ticketing/tools/**',
  'samples/Ticketing/scripts/e2e/**', 'samples/Ticketing/personas.json',
];

// The stories in a real browser: axe and screenshots (ADR-0060); and the site that publishes them (ADR-0016).
const STORIES = [
  'src/web/packages/storybook-*/**', 'docs-site/**', 'scripts/docs-site.mjs', 'scripts/lib/docs-site.mjs', '.github/workflows/docs-site.yml',
  'src/web/packages/ui-*/**', 'src/web/packages/account/**', 'scripts/story-tests.mjs', 'scripts/lib/story-tests.mjs',
];

const GLOB_PARTS = { '**/': '(?:.*/)?', '**': '.*', '*': '[^/]*' };
const toRegExp = (glob) =>
  new RegExp(`^${glob.replace(/[.+^${}()|[\]\\]/g, '\\$&').replace(/\*\*\/|\*\*|\*/g, (part) => GLOB_PARTS[part])}$`);

// Globs in order; a `!glob` excludes what the globs before it matched.
const matcher = (globs) => {
  const rules = globs.map((g) => (g.startsWith('!') ? { include: false, re: toRegExp(g.slice(1)) } : { include: true, re: toRegExp(g) }));
  return (file) => rules.reduce((hit, rule) => (rule.re.test(file) ? rule.include : hit), false);
};

const everything = matcher(EVERYTHING);
const notDotnet = matcher(NOT_DOTNET);
const jobs = { frontend: matcher(FRONTEND), pack: matcher(PACK), template: matcher(TEMPLATE), e2e: matcher(E2E), cli: matcher(CLI), stories: matcher(STORIES) };

export function affectedJobs(files) {
  const result = Object.fromEntries(ALL_JOBS.map((job) => [job, false]));
  for (const file of files) {
    if (everything(file)) return Object.fromEntries(ALL_JOBS.map((job) => [job, true]));
    if (!notDotnet(file)) result.dotnet = true;
    for (const [job, matches] of Object.entries(jobs)) if (matches(file)) result[job] = true;
  }
  if (result.pack) result.dotnet = true; // pack-smoke runs in the .NET job
  return result;
}
