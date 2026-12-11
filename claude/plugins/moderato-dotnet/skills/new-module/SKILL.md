---
name: new-module
description: Scaffolds a new module in a Moderato modular monolith with the dotnet new template and wires it into the host. Use when asked to add a business domain or module.
argument-hint: "<ModuleName> [Integration]"
disable-model-invocation: true
---

# New module

Run in the app root (the folder with `<App>.slnx`). Reference: `templates/README.md`, `dotnet-backend/references/architecture.md`.

1. **Generate**: `dotnet new moderato-module -n <Module> --app <App> [--integration <Name>]`
   - Creates 7 projects under `src/<Module>/` (Domain.Shared, Domain, Application.Contracts, Application, Infrastructure.Database, Api, Module; `--integration` adds `Infrastructure.<Name>`, an outbound HTTP adapter), `tests/<Module>.Domain.Tests`, `tests/<Module>.IntegrationTests`, `FollowingThe<Module>Conventions.cs` in the app's convention tests; adds them to the solution. Template missing: tell the user (`dotnet new install Moderato.Templates`).
2. **Wire into the host** (exact lines: `src/<Module>/README.md`):
   - `Program.cs`: `builder.AddModule<<Module>Module>();` above `if (HostSettings.HasModules)`.
   - `HostSettings.cs`: add `<Module>Names.Module` to `AuditedModules`.
   - `Migrations/DatabaseMigrations.cs`: `<Module>Migrations.MigrateUp(HostSettings.ConnectionString(configuration, <Module>Names.ConnectionStringName))` before `MigrateAudit`.
   - Connection string `<Module>` (falls back to `ConnectionStrings:Default`); with `--integration`: `Moderato:Http:Clients:<kebab>:BaseAddress` (the host refuses to start without it).
3. **Adapt**: schema and names are in `<Module>Names` (module name kebab-case = route prefix, schema camelCase); first migration `Create<Module>Tables` creates the schema objects and the outbox/idempotency tables; base translations `locales/en.json`, `nl.json`; permissions in `<Module>Permissions` (`All`).
4. **Verify**: `dotnet build` (0 warnings) and `dotnet test` pass (module, naming and convention tests are green; there are no features yet).
5. Add the first use case with `new-feature`; an ADR if the module introduces a new architectural choice.
