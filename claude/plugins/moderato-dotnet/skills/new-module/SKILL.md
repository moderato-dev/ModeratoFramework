---
name: new-module
description: Scaffolds a new module in a Moderato modular monolith with the dotnet new template and wires it into the host. Use when asked to add a business domain or module.
argument-hint: "<ModuleName> [Integration]"
disable-model-invocation: true
---

# New module

Run in the app root (the folder with `<App>.slnx`). Reference: `templates/README.md`, `dotnet-backend/references/architecture.md`.

1. **Generate**: `dotnet new moderato-module -n <Module> --app <App> [--integration <Name>]`
   - Creates 8 projects under `src/<Module>/` (Domain.Shared, Domain, Application.Contracts, Application, Infrastructure.Database, Database.Migrations, Api, Module; `--integration` adds `Infrastructure.<Name>`, an outbound HTTP adapter), `tests/<Module>.Domain.Tests`, `tests/<Module>.IntegrationTests`, `FollowingThe<Module>Conventions.cs` in the app's convention tests; adds them to the solution. Template missing: tell the user (`dotnet new install Moderato.Templates`).
2. **Wire into the composition and the Migrator** (exact lines: `src/<Module>/README.md`):
   - `src/<App>.Composition/AppComposition.cs` (until #131 moves it to each host's `AppModules.cs`, ADR-0044): `builder.AddModule<<Module>Module>();` above `if (HostSettings.HasModules)` (web and worker host both get it).
   - `src/<App>.Composition/HostSettings.cs`: add `<Module>Names.Module` to `AuditedModules`.
   - `src/<App>.Migrator/DatabaseMigrations.cs`: `cancellationToken.ThrowIfCancellationRequested();` and `<Module>.Database.Migrations.<Module>Migrations.MigrateUp(ConnectionString(configuration, <Module>Names.ConnectionStringName), loggerFactory)` before the audit module's lines.
   - Connection string `<Module>` (falls back to `ConnectionStrings:Default`); with `--integration`: `Moderato:Http:Clients:<kebab>:BaseAddress` (the host refuses to start without it).
3. **Adapt**: schema and names are in `<Module>Names` (module name kebab-case = route prefix `/api/<module>`, schema camelCase); first migration `Create<Module>Tables` (in `<Module>.Database.Migrations`) creates the schema objects and the outbox/idempotency tables; base translations `locales/en.json`, `nl.json`; permissions in `<Module>Permissions` (`All`).
   - Identity: add the module's roles/permissions to `Moderato:Bff:RolePermissions` (appsettings) and the roles to `compose/keycloak-realm.json`; users per tenant must match `Moderato:MultiTenancy:Tenants` (two per tenant; a convention test checks it). A module that publishes or subscribes to messages: regenerate `compose/servicebus-emulator.json` (`MODERATO_WRITE_EMULATOR_CONFIG=compose/servicebus-emulator.json dotnet test --project tests/<App>.ConventionTests`; a convention test fails when it is stale).
   - Fixture: the generated `<Module>Api` migrates every module through the Migrator's `DatabaseMigrations.RunAsync` (`OtherConnectionStringNames` + `MigrationConfiguration`); `MatchingTheSchemaToTheModel` checks the migrations against the DbContext (one test per DbContext); a module with an outbound integration needs its stub in every module fixture and in `<App>.FlowTests` (un-stubbed outbound HTTP fails at once).
4. **Verify**: `dotnet build` (0 warnings) and `dotnet test` pass (module, naming and convention tests are green; there are no features yet).
5. Add the first use case with `new-feature`; an ADR if the module introduces a new architectural choice.
