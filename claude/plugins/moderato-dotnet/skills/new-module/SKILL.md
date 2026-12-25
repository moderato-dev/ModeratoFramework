---
name: new-module
description: Scaffolds a new module in a Moderato modular monolith with the dotnet new template and wires it into the host. Use when asked to add a business domain or module.
argument-hint: "<ModuleName> [Integration]"
disable-model-invocation: true
---

# New module

Run in the app root (the folder with `<App>.slnx`). Reference: `templates/README.md`, `dotnet-backend/references/architecture.md`.

1. **Generate**: `dotnet new moderato-module -n <Module> --app <App> [--integration <Name>] [--single-tenant]`
   - `--single-tenant` exactly when `Directory.Build.props` has `<ModeratoMultiTenancy>false</ModeratoMultiTenancy>`: without it the module does not compile there.
   - Creates in the module's own folder `src/<Module>/` 8 projects (Domain.Shared, Domain, Application.Contracts, Application, Infrastructure.Database, Database.Migrations, Api, Module; `--integration` adds `Infrastructure.<Name>`, an outbound HTTP adapter) and its tests (`<Module>.Domain.Tests`, `<Module>.IntegrationTests`); `FollowingThe<Module>Conventions.cs` in the app's convention tests; adds them to the solution. Template missing: tell the user (`dotnet new install Moderato.Templates`).
2. **Wiring**: the hosts and the Migrator need no edit (`src/<Module>/README.md`):
   - Each host's `AppModules.cs` calls `builder.AddReferencedModules()`: the hosts reference `src/*/*.Module` by pattern, the generator adds the module and the audit module audits it (ADR-0044). A host with an explicit (ejected) list: add `builder.AddModule<<Module>Module>();` there if that host runs it.
   - Audit log: give the roles that may see it `<module>.audit.read-changes` and `<module>.audit.read-views` (`AppRoles.cs` or the `RolePermissions` setting); texts `audit.entity.<type>` and `audit.field.<type>.<field>` in the module's `locales`.
   - The Migrator references `src/*/*.Database.Migrations` by pattern; its generated `migrator.AddReferencedModules()` adds every assembly marked `[assembly: ModuleMigrationsAssembly]` (the template writes it in `<Module>Migrations.cs`).
   - Connection string `<Module>` (falls back to `ConnectionStrings:Default`); with `--integration`: `Moderato:Http:Clients:<kebab>:BaseAddress` (the host refuses to start without it).
3. **Adapt**: schema and names are in `<Module>Names` (module name = schema, camelCase: `HRModule` → `hrModule`; route prefix and permissions its kebab-case: `/api/hr-module`); first migration `Create<Module>Tables` (in `<Module>.Database.Migrations`) creates the schema objects and the outbox/idempotency tables; translations `locales/<language>.json` (the template ships en and nl; other app languages: `MODERATO_WRITE_LOCALES=1 dotnet test --project tests/<App>.ConventionTests` makes them match `languages.json`, then translate); permissions in `<Module>Permissions` (`All`).
   - Identity: add the module's roles/permissions to `Moderato:Bff:RolePermissions` (appsettings; an app with `AppRoles.cs`: there, or `Moderato:Identity:RolePermissions`) and the roles to `personas.json` (the fake OIDC provider, ADR-0036); personas' tenants (`tenant` = slug, `tenantId` = id) must match `Moderato:MultiTenancy:Tenants` (tenants in the database: `Seeding/DemoData.cs`) and their roles `RolePermissions` (a convention test checks it). A module that publishes or subscribes to messages: regenerate `compose/servicebus-emulator.json` (`MODERATO_WRITE_EMULATOR_CONFIG=compose/servicebus-emulator.json dotnet test --project tests/<App>.ConventionTests`; a convention test fails when it is stale).
   - App without sign-in (`--auth none`): no roles, permissions or personas; its use cases get `--allow-anonymous` (`new-feature`).
   - Fixture: the generated `<Module>Api` is a `ModuleFixture<<Module>Module>` (the module alone, no app host or Migrator reference; migrates with `<Module>Migrations.MigrateUp`, a fixed tenant GUID, set in the fixture: the module host is not the app's; single-tenant: `WithoutMultiTenancy()`); `MatchingTheSchemaToTheModel` checks the migrations against the DbContext (one test per DbContext); `BoundingEvery<Module>StringColumn` (convention tests) that no text column is `nvarchar(max)` by accident, `AuditingEvery<Module>Aggregate` that every aggregate is audited; `DeclaringTheUnitOfEvery<Module>Entity` that every entity declares its unit (app with units: `IsOwnedBy<TUnit>()`, `IUnitIsolatedDbContext` and `.UseUnitIsolation()` by hand, [units.md](../dotnet-backend/references/units.md)); a module with an outbound integration sets its address in `ConfigureHost`, stubs the handler per test, and in `<App>.FlowTests` (un-stubbed outbound HTTP fails at once); events of other modules: `Host.DeliverAsync`.
4. **Verify**: `dotnet build` (0 warnings) and `dotnet test` pass (module, naming and convention tests are green; there are no features yet).
5. Add the first use case with `new-feature`; an ADR if the module introduces a new architectural choice.
