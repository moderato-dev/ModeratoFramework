# ADR-0012: Package structure

Accepted · framework · 2026-12-08 · amended 2026-12-26 (#552: group folders, #555: family first)

## Context
- The domain must never load ASP.NET Core or EF Core, but should get results and IDs.
- Projects want a quick start, and sometimes fine-grained control.

## Decision
- Small packages, one concern each, only the dependencies of their layer (`src/README.md`). Base framework `net11.0`, set by `Moderato.Sdk`.
- Domain and Domain.Shared see BCL-only packages; Domain.Shared does not see `Moderato.Domain`.
- Layer packages bundle them per layer (`Layer.Api` = the ASP.NET Core packages except the opt-in `Bff`; `Layer.Infrastructure.EfCore` = the EF Core packages + `Messaging`; `Layer.Host` = Modularity, ServiceDefaults, Context, MultiTenancy, Auditing, Messaging + InProcess, Jobs + InMemory); a project can replace one by its parts ("eject"). Versions come from `Moderato.Sdk`.
- Edge packages that map to HTTP depend on `Moderato.AspNetCore.Endpoints` (module group, endpoint catalog, request/response header metadata that OpenAPI reads) and `Moderato.Localization` (translated problems).
- Source generators allowed for translations and strongly typed IDs only. Wiring stays explicit.
- `Moderato.Sdk` adds `Moderato.Analyzers` to every project; opt out per project with `<ModeratoAnalyzers>false</ModeratoAnalyzers>` (reason in the project file, human approval).
- Architecture rules: analyzers first (fastest feedback), then reflection-based tests in `Moderato.Testing.Architecture`. No external architecture library until IL-level rules (e.g. cycles) are needed.
- Hosting: Container Apps (scale to zero). Serverless (Azure Functions) stays possible later as a module edge; no package until an app needs it.
- Names, family first (#555): a package that binds a family to a technology is `Moderato.<Family>.<Technology>`: `Moderato.Files.AspNetCore`, `Moderato.Files.EntityFrameworkCore`. `Moderato.AspNetCore.*` and `Moderato.EntityFrameworkCore.*` are only packages without a family. They stay separate packages: code without HTTP never brings ASP.NET Core along. Older ADRs may use the old order.
- Names: layer packages `Moderato.Layer.*`; reusable business modules `Moderato.Modules.<Name>.*`; the `IModule` package is `Moderato.Modularity`.
- Packages lie in group folders, only those directly under `src/dotnet/` (#552): `Layers/`, `Modules/<Family>/`, `AspNetCore/` and `EntityFrameworkCore/` (packages without a family), `Core/` (loose basics), `Tooling/` (SDK, analyzers, CLI, templates, test support). A folder says where to find a package, not what it may reference: that is its level (ADR-0042), which the solution folders follow. Table: `scripts/lib/packages.mjs`.
- Everything of a family lies in one folder under `Modules/`: `Modules/Files/` holds the libraries `Moderato.Files.*` and the framework module `Moderato.Modules.Files.*`. Only `Moderato.Modules.*` is a framework module: it has tables or screens. The tests of the libraries stay in `tests/`.
- A module lies in one folder, its tests included (#409): a framework module in `src/dotnet/Modules/<Module>/`, an app's module in `src/<Module>/`. `tests/` holds only tests that span modules or test other packages. Test projects are never packed or published. Checked by `scripts/tests/module-folders.test.mjs` (framework) and `FrameworkConventions.ModulesKeepTheirProjectsTogether` (apps).
- The frontend of a framework module is one npm package in that folder (#413): `src/dotnet/Modules/<Module>/web/`, named `@moderato-dev/module-<module>` (kebab-case). `src/web/packages/` holds only shared packages that belong to no module. The pnpm workspace, format check, version sync, npm pack and CI job selection include it; .NET build and pack ignore it. Checked by `scripts/tests/module-frontends.test.mjs`. Apps keep `src/web/features/<name>/`.
- The layers of a framework module share one project, kept apart (#410): a folder and namespace per layer it needs, `Domain` ← `Application` ← `Infrastructure`, `Api`; `Infrastructure` and `Api` do not see each other; the module class and its registration lie in the root namespace, see every layer, and no layer sees them. Only `Infrastructure` uses the database provider. A module of a few files in one layer needs no folders. Checked by `FrameworkConventions.ModuleLayersPointInwards` (namespaces and method bodies) for every `Moderato.Modules.*` assembly.
- Split a framework module into projects only for a second database provider (`Moderato.Modules.<Name>.Infrastructure.<Provider>`) or a second host that needs only a part of it.
- Strongly typed IDs: the generator writes a catalog per Domain.Shared assembly, named `<Module>StronglyTypedIds.Catalog`; the module registers it explicitly (`services.AddStronglyTypedIds(BankingStronglyTypedIds.Catalog)`); each layer walks the catalog with a generic visitor (`Visit<TId, TValue>()`, no reflection): JSON + OpenAPI in the API, EF converters in the database, own visitor for new hosts. Route binding uses the generated `IParsable`.

## Consequences
- One package to install and version per framework module; the layer namespaces are the lines along which it splits later. Within one project only the test, not the compiler, stops a wrong dependency.
- A module is found, changed and moved as one folder; build settings and globs over `src/` must tell tests apart by name (`*Tests`).
- Many packages, manageable because all share one version.
