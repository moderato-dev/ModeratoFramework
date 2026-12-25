// Config files of the release gate (scripts/release-smoke.mjs, #203): a consumer that only knows two throwaway feeds, a NuGet
// folder and a local npm registry (Verdaccio), and resolves everything else fresh from nuget.org and npmjs.

/** Verdaccio: @moderato-dev/* only from what the gate publishes (a missing one fails loudly), everything else proxied from npmjs. */
export const verdaccioConfig = (storage) => `storage: ${storage}
auth:
  htpasswd:
    file: ${storage}/htpasswd
    max_users: -1
uplinks:
  npmjs:
    url: https://registry.npmjs.org/
packages:
  '@moderato-dev/*':
    access: $all
    publish: $anonymous
  '**':
    access: $all
    proxy: npmjs
log: { type: stdout, format: pretty, level: warn }
`;

/** The choices of the consumer: every one `moderato new` asks for, and the features that add the most code to a new app. */
export const consumerChoices = ['--auth', 'fake', '--tenant-resolvers', 'path', '--tenant-catalog', 'database', '--user-scope', 'per-tenant', '--mcp', '--languages', 'en,nl'];

/** The frontend steps after generating: the first run, then what the generated app's own `ci.yml` checks. */
export const frontendSteps = ['install', 'api:generate', 'build', 'format:check', 'typecheck', 'lint', 'test', 'size'];

/** Stops a process started with `detached` and everything it started: `npx` runs the registry as a child of its own. */
export function stopProcessTree(child) {
  try {
    if (process.platform === 'win32') child.kill();
    else process.kill(-child.pid, 'SIGTERM');
  } catch (error) {
    if (error.code !== 'ESRCH') throw error;
  }
}

/** nuget.config of the folder the consumer is generated in: the packed Moderato packages, then nuget.org; no other source. */
export const throwawayNugetConfig = (feedFolder) => `<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="moderato" value="${feedFolder}" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <clear />
    <packageSource key="moderato"><package pattern="Moderato.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
`;

/** The generated app's nuget.config with its Moderato feed pointed at the throwaway folder and the GitHub token section dropped. */
export function consumerNugetConfig(generated, feedFolder) {
  return generated
    .replace(/<add key="moderato" value="[^"]*" \/>/, `<add key="moderato" value="${feedFolder}" />`)
    .replace(/\s*<packageSourceCredentials>[\s\S]*?<\/packageSourceCredentials>/, '');
}

/** The generated app's .npmrc with the @moderato-dev registry pointed at the throwaway registry and the GitHub token line dropped. */
export const consumerNpmrc = (generated, registry) => generated
  .split(/\r?\n/)
  .filter((line) => !line.startsWith('//npm.pkg.github.com/'))
  .map((line) => (line.startsWith('@moderato-dev:registry=') ? `@moderato-dev:registry=${registry}` : line))
  .join('\n');
