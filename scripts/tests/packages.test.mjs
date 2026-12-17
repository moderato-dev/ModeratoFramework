import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import {
  packageId, parseNewPackageArgs, solutionFolder, packageCsproj, testCsproj, assemblyMarker,
  packageDoc, addProjectsToSlnx, addPackageVersion, packagePaths, tracksPublicApi, publicApiFile,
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

describe('solutionFolder groups packages like the package overview', () => {
  const cases = {
    'Moderato.Sdk': '/Build/', 'Moderato.Analyzers': '/Build/', 'Moderato.Analyzers.CodeFixes': '/Build/',
    'Moderato.Results': '/Core/', 'Moderato.StronglyTypedValues.Generators': '/Core/', 'Moderato.Localization': '/Core/', 'Moderato.Contracts': '/Core/',
    'Moderato.Context': '/Application/', 'Moderato.Jobs.Hangfire': '/Application/', 'Moderato.Messaging.Abstractions': '/Application/', 'Moderato.Modularity': '/Application/',
    'Moderato.AspNetCore.ETags': '/Edges/', 'Moderato.EntityFrameworkCore.StronglyTypedValues': '/Edges/', 'Moderato.Http': '/Edges/', 'Moderato.ServiceDefaults': '/Edges/', 'Moderato.Migrations': '/Edges/',
    'Moderato.Modules.Audit': '/Modules/', 'Moderato.Modules.Audit.Migrations': '/Modules/', 'Moderato.Testing.Integration': '/Testing/', 'Moderato.Testing.Integration.EntityFrameworkCore': '/Testing/', 'Moderato.Layer.Host': '/Layers/', 'Moderato.Templates': '/Templates/',
  };
  for (const [id, folder] of Object.entries(cases)) test(`${id} goes to ${folder}`, () => assert.equal(solutionFolder(id), folder));
  test('an unknown package goes to a folder that makes the gap visible', () => assert.equal(solutionFolder('Moderato.Unknown'), '/Other/'));
});

describe('packagePaths', () => {
  test('puts sources under src/dotnet, tests under tests and docs in the packages skill', () =>
    assert.deepEqual(packagePaths('Moderato.Results'), {
      project: 'src/dotnet/Moderato.Results/Moderato.Results.csproj',
      marker: 'src/dotnet/Moderato.Results/AssemblyMarker.cs',
      publicApiShipped: 'src/dotnet/Moderato.Results/PublicAPI.Shipped.txt',
      publicApiUnshipped: 'src/dotnet/Moderato.Results/PublicAPI.Unshipped.txt',
      testProject: 'tests/Moderato.Results.Tests/Moderato.Results.Tests.csproj',
      doc: 'claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Results.md',
    }));
});

describe('packageCsproj', () => {
  test('a runtime package inherits everything and declares nothing but its references', () => {
    const xml = packageCsproj({ id: 'Moderato.Jobs', refs: ['Moderato.Jobs.Abstractions'] });
    assert.match(xml, /^<Project Sdk="Microsoft.NET.Sdk">/);
    assert.match(xml, /<ProjectReference Include="\.\.\/Moderato\.Jobs\.Abstractions\/Moderato\.Jobs\.Abstractions\.csproj" \/>/);
    assert.doesNotMatch(xml, /TargetFramework|Version=/);
  });
  test('a package without references has no empty item group', () => assert.doesNotMatch(packageCsproj({ id: 'Moderato.Results' }), /ItemGroup/));
  test('an analyzer targets netstandard2.0 and is a Roslyn component', () => {
    const xml = packageCsproj({ id: 'Moderato.Analyzers', analyzer: true });
    assert.match(xml, /<TargetFramework>netstandard2\.0<\/TargetFramework>/);
    assert.match(xml, /<IsRoslynComponent>true<\/IsRoslynComponent>/);
  });
  test('a meta-package ships no build output and passes analyzers of its parts through', () => {
    const xml = packageCsproj({ id: 'Moderato.Layer.Domain', meta: true, refs: ['Moderato.Results', 'Moderato.Ids.Generators'] });
    assert.match(xml, /<IncludeBuildOutput>false<\/IncludeBuildOutput>/);
    assert.match(xml, /NU5128/);
    assert.match(xml, /Moderato\.Results\.csproj" PrivateAssets="none" \/>/);
    assert.match(xml, /Moderato\.Ids\.Generators\.csproj" PrivateAssets="none" \/>/);
  });
  test('output ends with a single newline', () => assert.match(packageCsproj({ id: 'Moderato.X' }), /<\/Project>\n$/));
});

describe('testCsproj', () => {
  test('is an xUnit v3 test project that references its package', () => {
    const xml = testCsproj({ id: 'Moderato.Results' });
    assert.match(xml, /<IsTestProject>true<\/IsTestProject>/);
    assert.match(xml, /<PackageReference Include="xunit\.v3" \/>/);
    assert.match(xml, /<ProjectReference Include="\.\.\/\.\.\/src\/dotnet\/Moderato\.Results\/Moderato\.Results\.csproj" \/>/);
    assert.doesNotMatch(xml, /Version=/);
  });
  test('contains no placeholder test', () => assert.doesNotMatch(testCsproj({ id: 'Moderato.X' }), /Compile/));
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
    assert.equal(addProjectsToSlnx(empty, '/Core/', ['src/a/A.csproj']),
      '<Solution>\n  <Folder Name="/Core/">\n    <Project Path="src/a/A.csproj" />\n  </Folder>\n</Solution>\n'));
  test('keeps projects in a folder sorted', () => {
    const one = addProjectsToSlnx(empty, '/Core/', ['src/b/B.csproj']);
    const two = addProjectsToSlnx(one, '/Core/', ['src/a/A.csproj']);
    assert.ok(two.indexOf('src/a/A.csproj') < two.indexOf('src/b/B.csproj'));
  });
  test('orders folders by layer, not alphabetically', () => {
    const s = addProjectsToSlnx(addProjectsToSlnx(empty, '/Layers/', ['l.csproj']), '/Build/', ['b.csproj']);
    assert.ok(s.indexOf('/Build/') < s.indexOf('/Layers/'));
  });
  test('is idempotent', () => {
    const once = addProjectsToSlnx(empty, '/Core/', ['src/a/A.csproj']);
    assert.equal(addProjectsToSlnx(once, '/Core/', ['src/a/A.csproj']), once);
  });
  test('leaves other folders untouched', () => {
    const s = '<Solution>\n  <Folder Name="/Solution Items/">\n    <File Path="global.json" />\n  </Folder>\n</Solution>\n';
    assert.match(addProjectsToSlnx(s, '/Core/', ['a.csproj']), /<File Path="global\.json" \/>/);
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
