import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const project = fileURLToPath(new URL('../../src/dotnet/Moderato.Results/Moderato.Results.csproj', import.meta.url));

// Evaluates one property of a project built with Moderato.Sdk, with CI markers removed unless given.
const property = (name, ci = {}) => {
  const env = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_NOLOGO: '1' };
  delete env.CI;
  delete env.TF_BUILD;
  delete env.GITHUB_ACTIONS;
  return execFileSync('dotnet', ['msbuild', project, `-getProperty:${name}`], { env: { ...env, ...ci }, encoding: 'utf8' }).trim();
};

describe('Moderato.Sdk', () => {
  // The commit hash in AssemblyInformationalVersion changes every assembly on every commit: a full rebuild each time.
  test('leaves the commit hash out of local builds, so they stay incremental across commits', () => {
    assert.equal(property('IncludeSourceRevisionInInformationalVersion'), 'false');
  });

  test('keeps the commit hash in CI builds, so released packages and apps stay traceable', () => {
    assert.equal(property('IncludeSourceRevisionInInformationalVersion', { CI: 'true' }), 'true');
  });

  // SourceLink writes the commit into *.sourcelink.json, a compiler input: same full rebuild per commit.
  test('asks git for source control data only in CI builds', () => {
    assert.equal(property('EnableSourceControlManagerQueries'), 'false');
    assert.equal(property('EnableSourceControlManagerQueries', { CI: 'true' }), 'true');
  });
});
