# Moderato.Templates

`dotnet new` templates derived from the compiled Banking reference: `moderato-app`, `moderato-module`, `moderato-feature`.

## Install
1. `dotnet new install Moderato.Templates` (from the Moderato feed; locally: `dotnet new install .nuget-local/Moderato.Templates.<version>.nupkg`)
2. Generate: app once, then modules and features inside the app root.

## Use
```bash
dotnet new moderato-app -n Ticketing                                # [--moderato-version x.y.z] [--local-feed <folder>]
cd Ticketing
dotnet new moderato-module -n Catalog --app Ticketing               # [--integration Sanctions]
dotnet new moderato-feature -n AddProduct --module Catalog --aggregate Product --kind command   # or query; [--area Products]
```

|Template|Creates|You still do (printed, exact lines in the generated files)|
|-|-|-|
|`moderato-app`|`.slnx`, `Ticketing.Host` (pipeline, `migrate`, OpenAPI at build, adapter switch, audit module), `ConventionTests`, `global.json` (Moderato.Sdk), `nuget.config`, `Directory.*`, `.devcontainer/`, `compose.yaml`, `CLAUDE.md`, `.claude/settings.json`, `README.md`|Replace the feed in `nuget.config` when generated with `--local-feed`|
|`moderato-module`|7 projects (+ `Infrastructure.<Integration>`), `Domain.Tests`, `IntegrationTests`, `<Module>ModuleConventions.cs`; adds them to the solution|Host: `AddModule<>()`, `HostSettings.AuditedModules`, migrate line (`src/<Module>/README.md`)|
|`moderato-feature`|Contract(s), error union (command), handler, endpoint, permission, domain + integration test|Module: handler + `Map<>()`, permission in `All`, translations (comment atop the endpoint)|

- The generated tests fail first, on purpose: `<Feature>Rules` (`Assert.Fail`) and the success case of `<Feature>OverHttp`; the handler throws `NotImplementedException`.
- Host and convention tests reference module projects by pattern; a host without modules skips the audit module and `MapModules` (both refuse to run empty).
- Third-party versions are in the app's `Directory.Packages.props` (copy of the framework's pins); `Directory.Build.targets` copies package XML docs next to the assemblies (OpenAPI examples).

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`--moderato-version`|framework version|`Moderato.Sdk` version in `global.json`|
|`--local-feed`|none|Folder of locally packed packages as the `moderato` source|
|`--integration`|none|Adds the outbound HTTP project; needs `Moderato:Http:Clients:<kebab>:BaseAddress`|
|`--kind`, `--area`|`command`, aggregate + `s`|Use case kind; folder, namespace and route segment|

## Rules
- Gate: `node scripts/template-smoke.mjs` (slow: packs, installs into an isolated hive, generates, builds with 0 warnings, tests).
- [architecture.md](../../dotnet-backend/references/architecture.md)
