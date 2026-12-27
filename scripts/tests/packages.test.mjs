import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import {
  packageId, parseNewPackageArgs, solutionFolder, packageLevel, levelRuleViolation, packageCsproj, testCsproj, assemblyMarker,
  packageDoc, addProjectsToSlnx, addPackageVersion, packagePaths, packageGroup, misplacedProjects, tracksPublicApi, publicApiFile, registrationNameViolation, genericRegistrationViolations,
} from '../lib/packages.mjs';

describe('packageId', () => {
  test('prefixes a short name with Moderato', () => assert.equal(packageId('Results'), 'Moderato.Results'));
  test('keeps a name that already starts with Moderato', () => assert.equal(packageId('Moderato.Jobs.InMemory'), 'Moderato.Jobs.InMemory'));
  test('rejects names that are not dotted PascalCase segments', () => {
    for (const bad of ['', 'results', 'Moderato.', 'Jobs..X', 'Jobs/X', 'Jobs X']) assert.throws(() => packageId(bad), /package name/i, bad);
  });
});

describe('parseNewPackageArgs', () => {
  test('defaults to a runtime package with tests and no references', () =>
    assert.deepEqual(parseNewPackageArgs(['Results']), { id: 'Moderato.Results', analyzer: false, meta: false, tests: true, refs: [] }));
  test('--analyzer marks a Roslyn component', () => assert.equal(parseNewPackageArgs(['Analyzers', '--analyzer']).analyzer, true));
  test('--no-tests skips the test project', () => assert.equal(parseNewPackageArgs(['X', '--no-tests']).tests, false));
  test('--meta makes a meta-package without tests', () => {
    const args = parseNewPackageArgs(['Layer.Domain', '--meta']);
    assert.equal(args.meta, true);
    assert.equal(args.tests, false);
  });
  test('--ref adds normalised project references, repeatable and comma separated', () =>
    assert.deepEqual(parseNewPackageArgs(['Jobs', '--ref', 'Jobs.Abstractions', '--ref', 'Moderato.Results,Ids']).refs,
      ['Moderato.Jobs.Abstractions', 'Moderato.Results', 'Moderato.Ids']));
  test('rejects a missing name, a second name and unknown flags', () => {
    assert.throws(() => parseNewPackageArgs([]), /usage/i);
    assert.throws(() => parseNewPackageArgs(['A', 'B']), /usage/i);
    assert.throws(() => parseNewPackageArgs(['A', '--nope']), /unknown option/i);
    assert.throws(() => parseNewPackageArgs(['A', '--ref']), /--ref needs/i);
  });
  test('rejects --analyzer together with --meta', () => assert.throws(() => parseNewPackageArgs(['A', '--analyzer', '--meta']), /together/));
});

describe('packageLevel places every package on its ADR-0042 level', () => {
  const cases = {
    'Moderato.Results': 0, 'Moderato.StronglyTypedValues': 0, 'Moderato.StronglyTypedValues.Generators': 0, 'Moderato.Localization.Generators': 0, 'Moderato.Contracts': 0,
    'Moderato.Domain': 1, 'Moderato.Context': 1, 'Moderato.Modularity': 1, 'Moderato.Localization': 1, 'Moderato.Jobs': 1, 'Moderato.Jobs.InMemory': 1, 'Moderato.Messaging.InProcess': 1,
    'Moderato.Http': 2, 'Moderato.Migrations': 2, 'Moderato.Jobs.Hangfire': 2, 'Moderato.AspNetCore.Identity': 2, 'Moderato.StronglyTypedValues.EntityFrameworkCore': 2, 'Moderato.Testing.Integration.EntityFrameworkCore': 2, 'Moderato.Hosting': 2,
    'Moderato.Modules.Audit': 3, 'Moderato.Modules.Audit.Migrations': 3,
    'Moderato.Sdk': 'tooling', 'Moderato.Analyzers.CodeFixes': 'tooling', 'Moderato.Templates': 'tooling', 'Moderato.Cli': 'tooling', 'Moderato.Layer.Host': 'bundle',
    '@moderato-dev/ui-contracts': 0, '@moderato-dev/api': 1, '@moderato-dev/shell': 2, '@moderato-dev/module-audit': 3, '@moderato-dev/generators': 'tooling',
  };
  for (const [id, level] of Object.entries(cases)) test(`${id} is on ${level}`, () => assert.equal(packageLevel(id), level));
  test('the suffix fixes the level: .Primitives on 0, .Abstractions on 1', () => {
    assert.equal(packageLevel('Moderato.Billing.Primitives'), 0);
    assert.equal(packageLevel('Moderato.Idempotency.Abstractions'), 1);
  });
  test('an unknown package has no level', () => assert.equal(packageLevel('Moderato.Unknown'), undefined));
});

describe('levelRuleViolation: a package references only lower levels (ADR-0042)', () => {
  const allowed = [
    ['Moderato.StronglyTypedValues', 'Moderato.Results', 'level 0 on level 0'],
    ['Moderato.Jobs', 'Moderato.Results', 'lower level'],
    ['Moderato.Jobs.InMemory', 'Moderato.Jobs', 'level 1: own family'],
    ['Moderato.Jobs', 'Moderato.MultiTenancy.Abstractions', "level 1: another family's .Abstractions"],
    ['Moderato.Messaging.Abstractions', 'Moderato.Domain', 'level 1: a foundation'],
    ['Moderato.AspNetCore.Bff', 'Moderato.AspNetCore.Endpoints', 'level 2: own family'],
    ['Moderato.Files.AspNetCore', 'Moderato.AspNetCore.Endpoints', 'level 2: same technology'],
    ['Moderato.Testing.Integration.EntityFrameworkCore', 'Moderato.Files.EntityFrameworkCore', 'level 2: test support, not a family of its technology'],
    ['Moderato.Testing.Integration', 'Moderato.AspNetCore.Endpoints', 'level 2: test support composes a host like an app'],
    ['Moderato.Hosting', 'Moderato.ServiceDefaults', 'level 2: host composition composes the level-2 integrations'],
    ['Moderato.Hosting', 'Moderato.AspNetCore.Endpoints', 'level 2: host composition composes the level-2 integrations'],
    ['Moderato.Modules.Audit', 'Moderato.Modules.Audit.Contracts', 'level 3: own module'],
    ['Moderato.Modules.Billing', 'Moderato.Modules.Identity.Contracts', "level 3: another module's contracts"],
    ['Moderato.Layer.Api', 'Moderato.AspNetCore.Endpoints', 'a bundle references across levels'],
    ['Moderato.Analyzers.CodeFixes', 'Moderato.Analyzers', 'tooling'],
    ['@moderato-dev/shell', '@moderato-dev/ui-contracts', 'js: lower level'],
    ['@moderato-dev/module-audit', '@moderato-dev/shell', 'js: a module on lower levels'],
  ];
  for (const [from, to, why] of allowed) test(`${from} may reference ${to} (${why})`, () => assert.equal(levelRuleViolation(from, to), undefined));
  const refused = [
    ['Moderato.Auditing.EntityFrameworkCore', 'Moderato.Modules.Audit.Contracts', /higher level/],
    ['Moderato.Idempotency.EntityFrameworkCore', 'Moderato.Idempotency.AspNetCore', /level 2.*own family/],
    ['Moderato.Jobs', 'Moderato.Messaging', /level 1.*own family.*Abstractions.*foundation/],
    ['Moderato.Modules.Billing', 'Moderato.Modules.Identity', /another module only through its contracts/],
    ['Moderato.Modules.Billing', 'Moderato.Modules.Audit.Contracts', /never through the audit module/],
    ['Moderato.Results', 'Moderato.Layer.Domain', /bundle/],
    ['Moderato.AspNetCore.Endpoints', 'Moderato.Testing.Integration', /only tests reference Testing/],
    ['Moderato.Testing.Integration', 'Moderato.Modules.Audit', /higher level/],
    ['Moderato.AspNetCore.Endpoints', 'Moderato.Hosting', /level 2.*own family/],
    ['Moderato.Hosting', 'Moderato.Modules.Audit', /higher level/],
    ['Moderato.Modules.Audit', 'Moderato.Testing.Integration', /only tests reference Testing/],
    ['Moderato.Results', 'Moderato.Unknown', /no level/],
    ['@moderato-dev/ui-tailwind', '@moderato-dev/shell', /level 2.*own family/],
    ['@moderato-dev/api', '@moderato-dev/size-budget', /tooling/],
    ['@moderato-dev/shell', '@moderato-dev/module-audit', /higher level/],
    ['@moderato-dev/module-identity', '@moderato-dev/module-audit', /another module only through its contracts/],
  ];
  for (const [from, to, rule] of refused) test(`${from} may not reference ${to}`, () => {
    const message = levelRuleViolation(from, to);
    assert.match(message ?? '', rule);
    assert.ok(message.includes(from) && message.includes(to), 'names both packages');
  });
});

describe('solutionFolder follows the package levels', () => {
  const cases = {
    'Moderato.Sdk': '/Build/', 'Moderato.Analyzers': '/Build/', 'Moderato.Analyzers.CodeFixes': '/Build/',
    'Moderato.Results': '/Level0/', 'Moderato.StronglyTypedValues.Generators': '/Level0/', 'Moderato.Contracts': '/Level0/',
    'Moderato.Localization': '/Level1/', 'Moderato.Context': '/Level1/', 'Moderato.Messaging.Abstractions': '/Level1/', 'Moderato.Modularity': '/Level1/',
    'Moderato.AspNetCore.ETags': '/Level2/', 'Moderato.Jobs.Hangfire': '/Level2/', 'Moderato.Http': '/Level2/', 'Moderato.Migrations': '/Level2/', 'Moderato.Hosting': '/Level2/',
    'Moderato.Modules.Audit': '/Modules/', 'Moderato.Modules.Audit.Migrations': '/Modules/', 'Moderato.Testing.Integration': '/Testing/', 'Moderato.Testing.Integration.EntityFrameworkCore': '/Testing/', 'Moderato.Layer.Host': '/Layers/', 'Moderato.Templates': '/Templates/', 'Moderato.Cli': '/Templates/',
  };
  for (const [id, folder] of Object.entries(cases)) test(`${id} goes to ${folder}`, () => assert.equal(solutionFolder(id), folder));
  test('a package without a level is refused and points to the level table', () => assert.throws(() => solutionFolder('Moderato.Unknown'), /no package level.*scripts\/lib\/packages\.mjs/));
});

describe('packagePaths', () => {
  test('puts sources in their group folder, tests under tests and docs in the packages skill', () =>
    assert.deepEqual(packagePaths('Moderato.Results'), {
      project: 'src/dotnet/Core/Moderato.Results/Moderato.Results.csproj',
      marker: 'src/dotnet/Core/Moderato.Results/AssemblyMarker.cs',
      publicApiShipped: 'src/dotnet/Core/Moderato.Results/PublicAPI.Shipped.txt',
      publicApiUnshipped: 'src/dotnet/Core/Moderato.Results/PublicAPI.Unshipped.txt',
      testProject: 'tests/Moderato.Results.Tests/Moderato.Results.Tests.csproj',
      doc: 'claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Results.md',
    }));
  test('puts a framework module and its tests in the folder of the module', () => {
    const paths = packagePaths('Moderato.Modules.Audit.Contracts');
    assert.equal(paths.project, 'src/dotnet/Modules/Audit/Moderato.Modules.Audit.Contracts/Moderato.Modules.Audit.Contracts.csproj');
    assert.equal(paths.publicApiUnshipped, 'src/dotnet/Modules/Audit/Moderato.Modules.Audit.Contracts/PublicAPI.Unshipped.txt');
    assert.equal(paths.testProject, 'src/dotnet/Modules/Audit/Moderato.Modules.Audit.Contracts.Tests/Moderato.Modules.Audit.Contracts.Tests.csproj');
  });
});

describe('packageGroup', () => {
  const cases = {
    'Moderato.Results': 'Core', 'Moderato.WebPush': 'Core', 'Moderato.StronglyTypedValues.EntityFrameworkCore': 'Core',
    'Moderato.AspNetCore.Bff.SqlServer': 'AspNetCore', 'Moderato.EntityFrameworkCore.Outbox': 'EntityFrameworkCore',
    'Moderato.Layer.Domain.Shared': 'Layers', 'Moderato.Testing.Integration.Mcp': 'Tooling', 'Moderato.Analyzers.CodeFixes': 'Tooling',
    'Moderato.Files.S3': 'Modules/Files', 'Moderato.Modules.Files.Migrations': 'Modules/Files', 'Moderato.Files.AspNetCore': 'Modules/Files',
    'Moderato.Auditing.Primitives': 'Modules/Audit', 'Moderato.Modules.Audit': 'Modules/Audit',
  };
  for (const [id, group] of Object.entries(cases)) test(`${id} lies in ${group}`, () => assert.equal(packageGroup(id), group));
  test('a package of an unknown family is refused and points to the group table', () => assert.throws(() => packageGroup('Moderato.Unknown'), /no group folder.*scripts\/lib\/packages\.mjs/));
});

describe('misplacedProjects', () => {
  test('accepts module projects and their tests in the folder of the module, and every other project', () =>
    assert.deepEqual(misplacedProjects([
      'src/dotnet/Modules/Audit/Moderato.Modules.Audit/Moderato.Modules.Audit.csproj',
      'src/dotnet/Modules/Audit/Moderato.Modules.Audit.Tests/Moderato.Modules.Audit.Tests.csproj',
      'src/dotnet/Core/Moderato.Modularity/Moderato.Modularity.csproj',
      'tests/Moderato.Results.Tests/Moderato.Results.Tests.csproj',
    ]), []));
  test('names each project outside its folder and where it belongs', () =>
    assert.deepEqual(misplacedProjects([
      'src/dotnet/Moderato.Modules.Audit/Moderato.Modules.Audit.csproj',
      'tests/Moderato.Modules.Audit.Tests/Moderato.Modules.Audit.Tests.csproj',
      'src/dotnet/Modules/Identity/Moderato.Modules.Audit.Contracts/Moderato.Modules.Audit.Contracts.csproj',
      'src/dotnet/Moderato.Results/Moderato.Results.csproj',
    ]), [
      'src/dotnet/Moderato.Modules.Audit/Moderato.Modules.Audit.csproj: belongs in src/dotnet/Modules/Audit/Moderato.Modules.Audit/',
      'tests/Moderato.Modules.Audit.Tests/Moderato.Modules.Audit.Tests.csproj: belongs in src/dotnet/Modules/Audit/Moderato.Modules.Audit.Tests/',
      'src/dotnet/Modules/Identity/Moderato.Modules.Audit.Contracts/Moderato.Modules.Audit.Contracts.csproj: belongs in src/dotnet/Modules/Audit/Moderato.Modules.Audit.Contracts/',
      'src/dotnet/Moderato.Results/Moderato.Results.csproj: belongs in src/dotnet/Core/Moderato.Results/',
    ]));
});

describe('packageCsproj', () => {
  test('a runtime package inherits everything and declares nothing but its references', () => {
    const xml = packageCsproj({ id: 'Moderato.Jobs', refs: ['Moderato.Jobs.Abstractions'] });
    assert.match(xml, /^<Project Sdk="Microsoft.NET.Sdk">/);
    assert.match(xml, /<ProjectReference Include="\.\.\/Moderato\.Jobs\.Abstractions\/Moderato\.Jobs\.Abstractions\.csproj" \/>/);
    assert.doesNotMatch(xml, /TargetFramework|Version=/);
  });
  test('a module references its own packages beside it and level packages above the module folders', () => {
    const xml = packageCsproj({ id: 'Moderato.Modules.Billing', refs: ['Moderato.Modules.Billing.Contracts', 'Moderato.Modules.Audit.Contracts', 'Moderato.Domain'] });
    assert.match(xml, /Include="\.\.\/Moderato\.Modules\.Billing\.Contracts\/Moderato\.Modules\.Billing\.Contracts\.csproj"/);
    assert.match(xml, /Include="\.\.\/\.\.\/Audit\/Moderato\.Modules\.Audit\.Contracts\/Moderato\.Modules\.Audit\.Contracts\.csproj"/);
    assert.match(xml, /Include="\.\.\/\.\.\/\.\.\/Core\/Moderato\.Domain\/Moderato\.Domain\.csproj"/);
  });
  test('a package without references has no empty item group', () => assert.doesNotMatch(packageCsproj({ id: 'Moderato.Results' }), /ItemGroup/));
  test('an analyzer targets netstandard2.0 and is a Roslyn component', () => {
    const xml = packageCsproj({ id: 'Moderato.Analyzers', analyzer: true });
    assert.match(xml, /<TargetFramework>netstandard2\.0<\/TargetFramework>/);
    assert.match(xml, /<IsRoslynComponent>true<\/IsRoslynComponent>/);
  });
  test('a meta-package ships no build output and passes analyzers of its parts through', () => {
    const xml = packageCsproj({ id: 'Moderato.Layer.Domain', meta: true, refs: ['Moderato.Results', 'Moderato.StronglyTypedValues.Generators'] });
    assert.match(xml, /<IncludeBuildOutput>false<\/IncludeBuildOutput>/);
    assert.match(xml, /NU5128/);
    assert.match(xml, /Moderato\.Results\.csproj" PrivateAssets="none" \/>/);
    assert.match(xml, /Moderato\.StronglyTypedValues\.Generators\.csproj" PrivateAssets="none" \/>/);
  });
  test('output ends with a single newline', () => assert.match(packageCsproj({ id: 'Moderato.Results' }), /<\/Project>\n$/));
});

describe('testCsproj', () => {
  test('is an xUnit v3 test project that references its package', () => {
    const xml = testCsproj({ id: 'Moderato.Results' });
    assert.match(xml, /<IsTestProject>true<\/IsTestProject>/);
    assert.match(xml, /<PackageReference Include="xunit\.v3" \/>/);
    assert.match(xml, /<ProjectReference Include="\.\.\/\.\.\/src\/dotnet\/Core\/Moderato\.Results\/Moderato\.Results\.csproj" \/>/);
    assert.doesNotMatch(xml, /Version=/);
  });
  test('of a framework module references the package beside it', () =>
    assert.match(testCsproj({ id: 'Moderato.Modules.Audit' }), /<ProjectReference Include="\.\.\/Moderato\.Modules\.Audit\/Moderato\.Modules\.Audit\.csproj" \/>/));
  test('contains no placeholder test', () => assert.doesNotMatch(testCsproj({ id: 'Moderato.Results' }), /Compile/));
});

describe('assemblyMarker', () => {
  test('is an internal static class in the package namespace', () => {
    const cs = assemblyMarker('Moderato.Jobs.InMemory');
    assert.match(cs, /^namespace Moderato\.Jobs\.InMemory;$/m);
    assert.match(cs, /internal static class AssemblyMarker/);
  });
});

describe('public API files', () => {
  test('a runtime package tracks its public API', () => assert.ok(tracksPublicApi({ analyzer: false, meta: false })));
  test('an analyzer and a meta-package do not (no assembly anyone compiles against)', () => {
    assert.ok(!tracksPublicApi({ analyzer: true, meta: false }));
    assert.ok(!tracksPublicApi({ analyzer: false, meta: true }));
  });
  test('a new file is empty apart from nullable tracking', () => assert.equal(publicApiFile, '#nullable enable\n'));
});

describe('packageDoc', () => {
  const template = '# Moderato.<Name>\n\n<One line: what it does.>\n\n## Install\n1. `<PackageReference Include="Moderato.<Name>" />` (or via `Moderato.Layer.<Layer>`)\n';
  test('fills the package name everywhere and keeps the other placeholders', () => {
    const doc = packageDoc(template, 'Moderato.Jobs.InMemory');
    assert.match(doc, /^# Moderato\.Jobs\.InMemory\n/);
    assert.match(doc, /Include="Moderato\.Jobs\.InMemory"/);
    assert.match(doc, /Moderato\.Layer\.<Layer>/);
    assert.doesNotMatch(doc, /<Name>/);
  });
  test('marks the package as a skeleton right under the title', () =>
    assert.match(packageDoc(template, 'Moderato.Results'), /^# Moderato\.Results\n\nStatus: skeleton/));
  test('works on a CRLF template', () => assert.match(packageDoc(template.replace(/\n/g, '\r\n'), 'Moderato.Results'), /Status: skeleton/));
});

describe('addProjectsToSlnx', () => {
  const empty = '<Solution>\n</Solution>\n';
  test('creates the folder and adds the project', () =>
    assert.equal(addProjectsToSlnx(empty, '/Level0/', ['src/a/A.csproj']),
      '<Solution>\n  <Folder Name="/Level0/">\n    <Project Path="src/a/A.csproj" />\n  </Folder>\n</Solution>\n'));
  test('keeps projects in a folder sorted', () => {
    const one = addProjectsToSlnx(empty, '/Level0/', ['src/b/B.csproj']);
    const two = addProjectsToSlnx(one, '/Level0/', ['src/a/A.csproj']);
    assert.ok(two.indexOf('src/a/A.csproj') < two.indexOf('src/b/B.csproj'));
  });
  test('orders folders by layer, not alphabetically', () => {
    const s = addProjectsToSlnx(addProjectsToSlnx(empty, '/Layers/', ['l.csproj']), '/Build/', ['b.csproj']);
    assert.ok(s.indexOf('/Build/') < s.indexOf('/Layers/'));
  });
  test('is idempotent', () => {
    const once = addProjectsToSlnx(empty, '/Level0/', ['src/a/A.csproj']);
    assert.equal(addProjectsToSlnx(once, '/Level0/', ['src/a/A.csproj']), once);
  });
  test('leaves other folders untouched', () => {
    const s = '<Solution>\n  <Folder Name="/Solution Items/">\n    <File Path="global.json" />\n  </Folder>\n</Solution>\n';
    assert.match(addProjectsToSlnx(s, '/Level0/', ['a.csproj']), /<File Path="global\.json" \/>/);
  });
});

describe('addPackageVersion', () => {
  const props = '<Project>\n  <ItemGroup>\n    <PackageVersion Include="Moderato.Jobs.Abstractions" Version="$(ModeratoVersion)" />\n    <PackageVersion Include="Moderato.Layer.Domain" Version="$(ModeratoVersion)" />\n  </ItemGroup>\n</Project>\n';
  test('adds a version next to the package of the same family', () => {
    const out = addPackageVersion(props, 'Moderato.Jobs');
    assert.match(out, /Moderato\.Jobs\.Abstractions" Version="\$\(ModeratoVersion\)" \/>\n {4}<PackageVersion Include="Moderato\.Jobs" Version="\$\(ModeratoVersion\)" \/>\n {4}<PackageVersion Include="Moderato\.Layer/);
  });
  test('adds an unrelated package at the end of the Moderato list', () =>
    assert.match(addPackageVersion(props, 'Moderato.Context'), /Layer\.Domain" Version="\$\(ModeratoVersion\)" \/>\n {4}<PackageVersion Include="Moderato\.Context"/));
  test('is idempotent', () => assert.equal(addPackageVersion(props, 'Moderato.Layer.Domain'), props));
});

describe('registrationNameViolation: a DI registration on the services or a host builder is named Add* (#28)', () => {
  const allowed = [
    ['static Moderato.Jobs.JobsServiceCollectionExtensions.AddModeratoJobs(this Microsoft.Extensions.DependencyInjection.IServiceCollection! services) -> Moderato.Jobs.ModeratoJobsBuilder!', 'Add* on the services'],
    ['static Moderato.Modularity.ModuleHostApplicationBuilderExtensions.AddModule<TModule>(this Microsoft.Extensions.Hosting.IHostApplicationBuilder! builder) -> Microsoft.Extensions.Hosting.IHostApplicationBuilder!', 'generic Add* on the host builder'],
    ['static Moderato.Modularity.ModuleHostApplicationBuilderExtensions.GetModuleRegistry(this Microsoft.Extensions.Hosting.IHostApplicationBuilder! builder) -> Moderato.Modularity.IModuleRegistry!', 'Get* reads and registers nothing'],
    ['static Moderato.ServiceDefaults.ModeratoServiceDefaultsExtensions.UseModeratoServiceDefaults(this Microsoft.AspNetCore.Builder.WebApplication! app) -> Microsoft.AspNetCore.Builder.WebApplication!', 'Use* on the built app (middleware)'],
    ['static Moderato.AspNetCore.Endpoints.EndpointRouteBuilderExtensions.MapModules(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder! app) -> Microsoft.AspNetCore.Routing.IEndpointRouteBuilder!', 'Map* on the endpoints'],
    ['static Moderato.Jobs.InMemory.InMemoryJobsBuilderExtensions.UseInMemory(this Moderato.Jobs.ModeratoJobsBuilder! jobs, System.Action<Moderato.Jobs.InMemory.InMemoryJobsOptions!>? configure = null) -> Moderato.Jobs.ModeratoJobsBuilder!', 'Use* on a Moderato builder (picks the one implementation)'],
    ['static Moderato.Jobs.JobsServiceCollectionExtensions.ReplaceModeratoJobsAdapter(this Microsoft.Extensions.DependencyInjection.IServiceCollection! services, System.Action<Moderato.Jobs.ModeratoJobsBuilder!>! configure) -> Microsoft.Extensions.DependencyInjection.IServiceCollection!', 'Replace* on the services (swaps a registration, like the native services.Replace)'],
    ['Moderato.Jobs.ModeratoJobsBuilder.Services.get -> Microsoft.Extensions.DependencyInjection.IServiceCollection!', 'a member that is not an extension method'],
  ];
  allowed.push(['Moderato.Jobs.JobsServiceCollectionExtensions.extension(Microsoft.Extensions.DependencyInjection.IServiceCollection!).AddModeratoJobs() -> Microsoft.Extensions.DependencyInjection.IServiceCollection!', 'Add* in a C# 14 extension block']);
  for (const [line, why] of allowed) test(`allows ${why}`, () => assert.equal(registrationNameViolation(line), undefined));
  const refused = [
    ['static X.Ext.RegisterJobs(this Microsoft.Extensions.DependencyInjection.IServiceCollection! services) -> Microsoft.Extensions.DependencyInjection.IServiceCollection!', 'RegisterJobs'],
    ['static X.Ext.UseBff(this Microsoft.Extensions.Hosting.IHostApplicationBuilder! builder) -> Microsoft.Extensions.Hosting.IHostApplicationBuilder!', 'UseBff'],
    ['static X.Ext.ConfigureIdentity<T>(this Microsoft.AspNetCore.Builder.WebApplicationBuilder! builder) -> Microsoft.AspNetCore.Builder.WebApplicationBuilder!', 'ConfigureIdentity'],
    ['static X.Ext.ReplacementJobs(this Microsoft.Extensions.DependencyInjection.IServiceCollection! services) -> Microsoft.Extensions.DependencyInjection.IServiceCollection!', 'ReplacementJobs'],
    ['static X.Ext.WithHangfire(this Microsoft.Extensions.Hosting.IHostBuilder! builder) -> Microsoft.Extensions.Hosting.IHostBuilder!', 'WithHangfire'],
  ];
  refused.push(['X.Ext.extension(Microsoft.Extensions.Hosting.IHostApplicationBuilder!).RegisterBff() -> Microsoft.Extensions.Hosting.IHostApplicationBuilder!', 'RegisterBff']);
  for (const [line, name] of refused) test(`refuses ${name} and names the method and the rule`, () => assert.match(registrationNameViolation(line) ?? '', new RegExp(`X\\.Ext\\.${name}\\b.*Add\\*`)));
});

describe('genericRegistrationViolations: a generic extension constrained to a host builder is a registration too (#28)', () => {
  test('allows Add* with the constraint on the next line', () => assert.deepEqual(genericRegistrationViolations(`
    public static TBuilder AddModeratoServiceDefaults<TBuilder>(this TBuilder builder, Action<Options>? configure = null)
        where TBuilder : IHostApplicationBuilder
    {`, 'A.cs'), []));
  test('allows an endpoint convention on a TBuilder constrained to IEndpointConventionBuilder', () => assert.deepEqual(genericRegistrationViolations(
    'public static TBuilder WithLongRequestTimeout<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder', 'A.cs'), []));
  test('refuses another name on a TBuilder constrained to IHostApplicationBuilder and names file and method', () => {
    const violations = genericRegistrationViolations(`
      public static TBuilder ConfigureDefaults<TBuilder>(this TBuilder builder, Action<Options>? configure = null)
          where TBuilder : Microsoft.Extensions.Hosting.IHostApplicationBuilder =>
          builder;`, 'src/X/Ext.cs');
    assert.equal(violations.length, 1);
    assert.match(violations[0], /src\/X\/Ext\.cs.*ConfigureDefaults.*Add\*/);
  });
  test('refuses a TBuilder constrained to IServiceCollection', () => assert.equal(genericRegistrationViolations(
    'public static T UseThing<T>(this T services) where T : IServiceCollection', 'A.cs').length, 1));
});
