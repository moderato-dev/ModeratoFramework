import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join, dirname } from 'node:path';

// #404: the app template ships GitHub Actions CI and a Bicep base for App Service, and no Azure Pipelines file.
const root = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const read = (file) => readFileSync(join(root, file), 'utf8');
const ci = read('templates/app/.github/workflows/ci.yml');

describe('the app template CI', () => {
  test('is GitHub Actions only: no Azure Pipelines or Azure DevOps file', () => {
    for (const f of ['templates/app/azure-pipelines.yml', 'templates/app/.azuredevops']) assert.equal(existsSync(join(root, f)), false, f);
    assert.equal(existsSync(join(root, 'templates/app/.github/pull_request_template.md')), true);
  });
  test('is economical: pull requests (not drafts), release tags and by hand; no push to branches; a new run cancels the old', () => {
    assert.match(ci, /\non:\n {2}pull_request:[^\n]*\n {2}push:\n {4}tags: \['v\*'\]\n {2}workflow_dispatch:/);
    assert.match(ci, /cancel-in-progress: true/);
    assert.match(ci, /backend:\n {4}if: [^\n]*pull_request\.draft != true/);
  });
  test('a label gets its own concurrency group: it never cancels the build and test jobs (#404)', () => {
    assert.match(ci, /group: [^\n]*github\.event\.action == 'labeled'/);
  });
  test('runs build, fast and slow tests, OpenAPI drift, the frontend checks and the Bicep lint', () => {
    for (const text of ['dotnet build ModeratoApp.slnx', 'dotnet test --solution ModeratoApp.slnx -c Release --no-build', 'ModeratoSlowTests=true', 'git diff --exit-code -- src/ModeratoApp.Host/openapi', 'pnpm format:check && pnpm api:check && pnpm typecheck && pnpm lint && pnpm test && pnpm size', 'az bicep build --file infra/main.bicep'])
      assert.ok(ci.includes(text), text);
  });
  test('the Playwright flows run only by hand or on the e2e label', () => {
    assert.match(ci, /e2e:\n {4}if: github\.event\.inputs\.e2e == 'true' \|\| \(.*'e2e'\)\)/);
    assert.match(ci, /node scripts\/e2e\/run\.mjs/);
  });
});

describe('the Bicep base for App Service', () => {
  const bicep = read('templates/app/infra/main.bicep');
  test('has the web app with a managed identity, HTTPS only, TLS 1.2 and no FTPS, plus monitoring and Entra-only SQL', () => {
    for (const text of ["'Microsoft.Web/sites@", "type: 'SystemAssigned'", 'httpsOnly: true', "minTlsVersion: '1.2'", "ftpsState: 'Disabled'", "'Microsoft.Insights/components@", 'azureADOnlyAuthentication: true'])
      assert.ok(bicep.includes(text), text);
  });
  test('PSRule expands the parameter files and audits SQL (#404)', () => {
    const rule = read('templates/app/ps-rule.yaml');
    assert.match(rule, /AZURE_BICEP_PARAMS_FILE_EXPANSION: true/);
    assert.ok(bicep.includes('auditingSettings@') && bicep.includes('SQLSecurityAuditEvents'));
  });
  test('PSRule excludes the 0.0.0.0 rule by its real id and states the right plan reason (#404)', () => {
    const rule = read('templates/app/ps-rule.yaml');
    assert.match(rule, /- Azure\.SQL\.AllowAzureAccess/);
    assert.doesNotMatch(rule, /Azure\.SQL\.FirewallIPRange/);
    assert.doesNotMatch(rule, /acc and prd set P1v3/);
    assert.ok(bicep.includes('clientAffinityEnabled: false'));
    for (const m of rule.matchAll(/^\s+- (Azure\.\S+)/gm)) assert.ok(rule.split('\n').some((l, i, a) => l.includes(m[1]) && a.slice(0, i).reverse().find((x) => x.trim().startsWith('#'))?.includes('Expires')), m[1]);
  });
  test('has a parameter file per environment', () => {
    for (const env of ['tst', 'acc', 'prd']) assert.match(read(`templates/app/infra/${env}.bicepparam`), new RegExp(`using './main\\.bicep'[\\s\\S]*param environment = '${env}'`));
  });
});
