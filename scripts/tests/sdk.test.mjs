import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const project = fileURLToPath(new URL('../../src/dotnet/Core/Moderato.Results/Moderato.Results.csproj', import.meta.url));

const sdkFile = (name) => readFileSync(new URL(`../../src/dotnet/Tooling/Moderato.Sdk/Sdk/${name}`, import.meta.url), 'utf8');

// Evaluates a project built with Moderato.Sdk, with CI markers removed unless given.
const evaluate = (args, ci = {}) => {
  const env = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_NOLOGO: '1' };
  delete env.CI;
  delete env.TF_BUILD;
  delete env.GITHUB_ACTIONS;
  return execFileSync('dotnet', ['msbuild', project, ...args], { env: { ...env, ...ci }, encoding: 'utf8' }).trim();
};
const property = (name, ci = {}) => evaluate([`-getProperty:${name}`], ci);
const globalConfigs = (args = [], ci = {}) =>
  JSON.parse(evaluate(['-getItem:GlobalAnalyzerConfigFiles', ...args], ci)).Items.GlobalAnalyzerConfigFiles.map((i) => i.Filename);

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

  // Gate-only rules (#91): expensive checks that a skill prevents run at the gate (CI, local verify), not every build.
  test('leaves gate-only analyzer rules out of local builds', () => {
    assert.equal(property('ModeratoStrictAnalysis'), 'false');
    assert.ok(!globalConfigs().includes('Moderato.Strict'));
  });

  test('runs gate-only analyzer rules in CI builds', () => {
    assert.equal(property('ModeratoStrictAnalysis', { CI: 'true' }), 'true');
    assert.ok(globalConfigs([], { CI: 'true' }).includes('Moderato.Strict'));
  });

  test('runs gate-only analyzer rules locally on request (verify)', () => {
    assert.ok(globalConfigs(['-p:ModeratoStrictAnalysis=true']).includes('Moderato.Strict'));
  });

  // Layout (#213): `if (x)` and its statement never share a line; built-in IDE2001, enforced in the build.
  test('puts an embedded statement on its own line', () => {
    const config = sdkFile('Moderato.globalconfig');
    assert.match(config, /^csharp_style_allow_embedded_statements_on_same_line_experimental = false:warning$/m);
    assert.match(config, /^dotnet_diagnostic\.IDE2001\.severity = warning$/m);
  });

  // Dispose analysis is noise in tests (fixtures and hosts own disposal) and costs the most analyzer time there.
  test('turns CA2000 and CA1812 off in test projects only', () => {
    assert.match(sdkFile('Moderato.Tests.globalconfig'), /^dotnet_diagnostic\.CA2000\.severity = none$/m);
    assert.match(sdkFile('Moderato.Tests.globalconfig'), /^dotnet_diagnostic\.CA1812\.severity = none$/m);
    assert.doesNotMatch(sdkFile('Moderato.globalconfig'), /CA2000|CA1812/);
  });

  // Migration classes carry their number in the name (M_20261223_0002_Name): underscores are intended there only.
  test('turns CA1707 off in migration projects only', () => {
    assert.match(sdkFile('Moderato.Migrations.globalconfig'), /^dotnet_diagnostic\.CA1707\.severity = none$/m);
    assert.match(sdkFile('Sdk.targets'), /Condition="\$\(MSBuildProjectName\.EndsWith\('\.Migrations'\)\)"[^]*?Moderato\.Migrations\.globalconfig/);
    assert.doesNotMatch(sdkFile('Moderato.globalconfig'), /CA1707/);
  });

  // The XML comment generator of Microsoft.AspNetCore.OpenApi only runs for interceptors in this namespace.
  test('lets the OpenAPI XML comment generator intercept the host AddOpenApi call', () => {
    assert.match(property('InterceptorsNamespaces'), /(^|;)Microsoft\.AspNetCore\.OpenApi\.Generated(;|$)/);
  });

  describe('ModeratoOpenApiXmlDocs', () => {
    const sdkProps = fileURLToPath(new URL('../../src/dotnet/Tooling/Moderato.Sdk/Sdk/Sdk.props', import.meta.url));
    // Runs the target on fake resolved references: a Moderato package, a project reference and a third-party package, each with an XML file.
    const additionalFiles = () => {
      const dir = mkdtempSync(join(tmpdir(), 'moderato-sdk-'));
      try {
        const reference = (name, source) => {
          writeFileSync(join(dir, `${name}.dll`), '');
          writeFileSync(join(dir, `${name}.xml`), '<doc />');
          return `<ReferencePath Include="${join(dir, `${name}.dll`)}" ReferenceSourceTarget="${source}" />`;
        };
        const csproj = join(dir, 'Consumer.csproj');
        writeFileSync(csproj, `<Project>
  <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
  <Import Project="${sdkProps}" />
  <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />
  <Target Name="Seed" BeforeTargets="ModeratoOpenApiXmlDocs">
    <ItemGroup>${reference('Moderato.Contracts', '')}${reference('Company.Shared', 'ProjectReference')}${reference('Other.Library', '')}</ItemGroup>
  </Target>
</Project>`);
        const out = execFileSync('dotnet', ['msbuild', csproj, '-t:ModeratoOpenApiXmlDocs', '-getItem:AdditionalFiles'], { encoding: 'utf8' });
        return JSON.parse(out).Items.AdditionalFiles.map((i) => i.Filename).sort();
      } finally {
        rmSync(dir, { recursive: true, force: true });
      }
    };

    test('adds the XML docs of Moderato packages and project references, not of other packages', () => {
      assert.deepEqual(additionalFiles(), ['Company.Shared', 'Moderato.Contracts']);
    });
  });

  // ADR-0012: an app's module folder holds its tests; publishing or packing the solution leaves them out.
  test('never packs or publishes a test project', () => {
    const { IsPackable, IsPublishable } = JSON.parse(evaluate(['-p:IsTestProject=true', '-getProperty:IsPackable,IsPublishable'])).Properties;
    assert.deepEqual({ IsPackable, IsPublishable }, { IsPackable: 'false', IsPublishable: 'false' });
  });

  // The Web SDK writes web.config after Publish, also when IsPublishable=false skipped the publish itself (#197).
  test('publishing a web project that is not publishable succeeds and writes nothing', () => {
    const sdkProps = fileURLToPath(new URL('../../src/dotnet/Tooling/Moderato.Sdk/Sdk/Sdk.props', import.meta.url));
    const dir = mkdtempSync(join(tmpdir(), 'moderato-sdk-'));
    try {
      const csproj = join(dir, 'Tool.csproj');
      writeFileSync(csproj, `<Project>
  <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk.Web" />
  <Import Project="${sdkProps}" />
  <PropertyGroup><IsPublishable>false</IsPublishable></PropertyGroup>
  <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk.Web" />
</Project>`);
      const { status, stdout } = spawnSync('dotnet', ['msbuild', csproj, '-t:Publish', '-p:Configuration=Release', '-nologo'], { encoding: 'utf8' });
      assert.equal(status, 0, stdout);
      assert.deepEqual(readdirSync(dir, { recursive: true }).filter((file) => /web\.config$|publish$/.test(file)), []);
    } finally {
      rmSync(dir, { recursive: true, force: true });
    }
  });

  test('still writes the web.config of a project that is published', () => {
    assert.equal(property('IsTransformWebConfigDisabled'), '');
  });

  // ADR-0042: one switch per app adds the multitenancy package that matches each layer package (like UseWPF).
  describe('ModeratoMultiTenancy', () => {
    const sdkProps = fileURLToPath(new URL('../../src/dotnet/Tooling/Moderato.Sdk/Sdk/Sdk.props', import.meta.url));
    // A consumer project outside the repo: Moderato.Sdk props, the given layer package, Moderato.Project.targets after the body.
    const references = (layer, args = []) => {
      const dir = mkdtempSync(join(tmpdir(), 'moderato-sdk-'));
      try {
        const csproj = join(dir, 'Consumer.csproj');
        writeFileSync(csproj, `<Project>
  <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />
  <Import Project="${sdkProps}" />
  <ItemGroup><PackageReference Include="${layer}" /></ItemGroup>
  <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />
</Project>`);
        const out = execFileSync('dotnet', ['msbuild', csproj, '-getItem:PackageReference', ...args], { encoding: 'utf8' });
        return JSON.parse(out).Items.PackageReference.map((i) => i.Identity).filter((id) => id.startsWith('Moderato.') && id !== 'Moderato.Analyzers').sort();
      } finally {
        rmSync(dir, { recursive: true, force: true });
      }
    };

    test('is off by default: a layer package brings no multitenancy package', () => {
      assert.deepEqual(references('Moderato.Layer.Domain.Shared'), ['Moderato.Layer.Domain.Shared']);
    });

    for (const [layer, family] of [
      ['Moderato.Layer.Domain.Shared', 'Moderato.MultiTenancy.Primitives'],
      ['Moderato.Layer.Domain', 'Moderato.MultiTenancy.Primitives'],
      ['Moderato.Layer.Contracts', 'Moderato.MultiTenancy.Primitives'],
      ['Moderato.Layer.Application', 'Moderato.MultiTenancy.Abstractions'],
      ['Moderato.Layer.Api', 'Moderato.MultiTenancy.AspNetCore'],
      ['Moderato.Layer.Infrastructure.EfCore', 'Moderato.MultiTenancy.EntityFrameworkCore'],
      ['Moderato.Layer.Host', 'Moderato.MultiTenancy'],
    ]) test(`when on, adds ${family} next to ${layer}`, () => {
      assert.deepEqual(references(layer, ['-p:ModeratoMultiTenancy=true']), [layer, family].sort());
    });

    test('when on, adds nothing next to a package that is no layer package', () => {
      assert.deepEqual(references('Moderato.Results', ['-p:ModeratoMultiTenancy=true']), ['Moderato.Results']);
    });

    for (const [layer, ...family] of [
      ['Moderato.Layer.Domain.Shared', 'Moderato.Units.Primitives'],
      ['Moderato.Layer.Domain', 'Moderato.Units.Primitives'],
      ['Moderato.Layer.Contracts', 'Moderato.Units.Primitives'],
      ['Moderato.Layer.Infrastructure.EfCore', 'Moderato.Units.EntityFrameworkCore'],
      ['Moderato.Layer.Application', 'Moderato.Units.Abstractions'],
      ['Moderato.Layer.Api', 'Moderato.Units.AspNetCore'],
      ['Moderato.Layer.Host', 'Moderato.Units.AspNetCore', 'Moderato.Units'],
    ]) test(`ModeratoUnits adds ${family.join(' and ')} next to ${layer}`, () => {
      assert.deepEqual(references(layer, ['-p:ModeratoUnits=true']), [layer, ...family].sort());
    });
  });

  // #53: an app never copies the framework's third-party pins into its Directory.Packages.props.
  describe('third-party versions', () => {
    const versions = () => Object.fromEntries(JSON.parse(evaluate(['-getItem:PackageVersion'])).Items.PackageVersion.map((i) => [i.Identity, i.Version]));

    test('come from the SDK, including the transitive security pins', () => {
      const v = versions();
      for (const id of ['Microsoft.EntityFrameworkCore', 'Hangfire.Core', 'Newtonsoft.Json', 'Microsoft.Bcl.Cryptography', 'xunit.v3']) assert.ok(v[id], id);
    });

    test('are listed once: the framework repo file only has what the SDK does not', () => {
      const sdk = new Set([...sdkFile('Moderato.ThirdParty.props').matchAll(/PackageVersion Include="([^"]+)"/g)].map((m) => m[1]));
      const repo = [...readFileSync(new URL('../../Directory.Packages.props', import.meta.url), 'utf8').matchAll(/PackageVersion Include="([^"]+)"/g)].map((m) => m[1]);
      assert.deepEqual(repo.filter((id) => sdk.has(id)), []);
    });

    test('the app template lists none of them', () => {
      const app = readFileSync(new URL('../../templates/app/Directory.Packages.props', import.meta.url), 'utf8');
      assert.doesNotMatch(app.replace(/<!--[\s\S]*?-->/g, ''), /<PackageVersion /);
    });
  });

  // #53: the XML docs of NuGet packages are copied next to a host's assemblies.
  test('a host copies the XML docs of its NuGet packages to the output, unless opted out', () => {
    const targets = sdkFile('Moderato.Project.targets');
    assert.match(targets, /Target Name="ModeratoCopyPackageXmlDocs"[^>]*\s+Condition="'\$\(OutputType\)' == 'Exe' and '\$\(ModeratoCopyPackageXmlDocs\)' != 'false'"/);
  });
});
