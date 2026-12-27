# Package overview

Small packages, each with one job and only the dependencies of its layer. `Moderato.Layer.*` packages bundle them per layer for a quick start; replace a layer package by its parts when a project needs control. Versions always come from `Moderato.Sdk`. Every package has a doc `<Package>.md` in this folder (also its nupkg README).

## Namespaces
The namespace is the package name, extension methods included (`AddModeratoJobs` → `using Moderato.Jobs;`). Find the type in the tables below or in `<Package>.md`: its package is the `using`. A layer package has no types: use the namespace of the part. Exceptions:

|Package|Namespace|
|-|-|
|`Moderato.StronglyTypedValues`: JSON converter bases|`Moderato.StronglyTypedValues.Json`|
|`Moderato.Modules.<Name>` (not AuthorizationServer: its package name): its builder and stored user (`IdentityModuleBuilder`)|`Moderato.Modules.<Name>.Infrastructure`|
|`Moderato.Modules.<Name>`: its `*Tables` type (`AuditTables`)|`Moderato.Modules.<Name>.Infrastructure.Database`|
|`Moderato.Modules.<Name>.Migrations`: `AddAudit()`, `AddIdentity()`, … on the Migrator|`Moderato.Migrations`|
|`Moderato.Modules.AuthorizationServer.KeyVault`|`Moderato.Modules.AuthorizationServer`|

## Build tooling (outside the levels)
|Package|Contents|Depends on|
|-|-|-|
|`Moderato.Sdk`|MSBuild SDK: strict props, `.globalconfig`, lock files, `Moderato.*` versions, adds `Moderato.Analyzers` (opt out: `<ModeratoAnalyzers>false</ModeratoAnalyzers>`)|—|
|`Moderato.Analyzers`|`MOD0xxx`: results (never discard, exhaustive switches), `Is`/`Has`/`Can`, no `IQueryable` from repositories, no `DateTime.Now`, layer and module references; code fixes (`Moderato.Analyzers.CodeFixes`, same package)|analyzer only|
|`Moderato.Templates`|`dotnet new` template pack: `moderato-app`, `moderato-module`, `moderato-feature` (installed, not referenced)|—|
|`Moderato.Cli`|Start CLI (.NET tool `moderato`): `dnx Moderato.Cli new <App>` installs the matching templates, generates, configures Claude Code and builds; parameters in a shipped JSON Schema (run, not referenced)|—|

## Package levels (ADR-0042)
A package depends only on lower levels. The suffix shows the project layer: `.Primitives` (level 0) → `Domain.Shared`, contracts, messages; `.Abstractions` (level 1) → `Application` and up; no suffix (runtime package, level 1) → `Module`, host, adapters; a technology segment (level 2) → `Api`, `Infrastructure.*`, host. Each package's `<Description>` starts with its project layer. An opt-in family (multitenancy: `ModeratoMultiTenancy`, units: `ModeratoUnits`, [Moderato.Sdk](Moderato.Sdk.md)) is referenced only by apps that use it.

## Level 0: no dependencies beyond the BCL
|Package|Contents|
|-|-|
|`Moderato.Results`|`Result<T, TError>`, `Result<TError>`, `DomainError`, error kinds (`NotFoundError`, `RuleViolationError`, …), `ConcurrencyConflictError`, `StaleVersionError`|
|`Moderato.StronglyTypedValues`|`[StronglyTypedId]`, `IStronglyTypedValue<TSelf, TValue>`, `IId<TSelf, TValue>`, `IStronglyTypedValueCatalog`, `IStronglyTypedValueVisitor`, `AddStronglyTypedValues`, `[ValueObject<TValue>]`, `IValueObject`, JSON converter bases|
|`Moderato.StronglyTypedValues.Generators`|Per ID: `IParsable`, `IId` implementation, `[JsonConverter]`; per value object: `Create`, `TryCreate`, `From`, parsing, `[JsonConverter]`; per assembly: `<Module>StronglyTypedValues.Catalog`|
|`Moderato.Contracts`|`PageRequest`, `PagedResult`, `SortDirection`, `SettingOrigin`|
|`Moderato.Localization.Generators`|Translation keys from `DomainError`, `MODL0xx` analyzer for locale files|
|`Moderato.MultiTenancy.Primitives`|`TenantId` (GUID, the key), `TenantSlug` (readable name), `InvalidTenantSlugError`; opt-in|
|`Moderato.Units.Primitives`|`Unit`, `Unit<TParent>` (base of the app's unit types), `UnitId`; opt-in|
|`Moderato.Auditing.Primitives`|Audit record model (`AuditLevel`, `AuditValue`, `AuditRecord`, …) and wire contract `AuditRecordedIntegrationEvent`|

## Level 1: building blocks without third-party technology
Handlers see only `.Abstractions`; runtime packages hold the default implementation and the ports only adapters implement; the host wires them once.

|Package|Contents|
|-|-|
|`Moderato.Domain`|`AggregateRoot`, `IDomainEvent`|
|`Moderato.Context`|Execution context (trace, culture, user, tenant, audit scope) shared by requests, jobs and messages|
|`Moderato.Authorization`|Resource-based checks in a handler: `CanAsync`, `HasPermission`, `FindUserId` (on `Microsoft.AspNetCore.Authorization`, no web framework)|
|`Moderato.Modularity`|`IModule`, `AddModule<T>()`|
|`Moderato.Modularity.Generators`|`builder.AddReferencedModules()`: one `AddModule<T>()` per referenced module, generated in a host project (`AppModules.g.cs`)|
|`Moderato.Localization`|JSON + ICU `IStringLocalizer`|
|`Moderato.MultiTenancy.Abstractions` · `Moderato.MultiTenancy`|`ITenantContext`, `ITenantCatalog` · implementation, configured catalog; opt-in|
|`Moderato.Units.Abstractions` · `Moderato.Units`|`IUnitRepository<TUnit>`: load and save units; `IUnitAccess`, `VisibleUnits`, `IUnitTree`: where the user has a permission · `UnitPath`, `IUnitContext`: the unit of the scope; opt-in|
|`Moderato.Auditing.Abstractions` · `Moderato.Auditing`|`IAuditScopeFactory`, `IAuditScope` · ambient scope, audit policy, runtime ports (`IAuditPolicy`, `IAuditRecordSink`)|
|`Moderato.Settings.Abstractions` · `Moderato.Settings`|`ISettingsWriter`, `ISettingInspector`, `SettingLimit`, `SettingLayer`, `SecretReference`, `ISecretReader` · `AddSettings<T>`: a module's settings as layered options with limits and locks, ports `ISettingValueSource`, `ISecretStore` (ADR-0058)|
|`Moderato.Idempotency.Abstractions`|`IIdempotencyStore` port and its key, request, response, claim (a store exists without ASP.NET Core)|
|`Moderato.Jobs.Abstractions` · `Moderato.Jobs`|`IJob<TArgs>`, `IJobScheduler`, schedules · job runtime, adapter ports (`IJobBackend`, `IRecurringJobs`)|
|`Moderato.Jobs.InMemory`|In-memory job adapter (tests, local)|
|`Moderato.Messaging.Abstractions` · `Moderato.Messaging`|`IOutbox`, handlers, `MessageOutcome` · registration, relay, pump, adapter ports (`IMessageTransport`, `IOutboxStore`, `IMessagingRegistry`)|
|`Moderato.Messaging.InProcess`|In-process transport (modular monolith, tests)|
|`Moderato.Files.Abstractions`|`FileUpload`, `IFiles`, `IFileUploads`, file errors: what a module's Application sees; opt-in|
|`Moderato.Files`|`IFileStorage`: files in configured containers, kept apart per tenant; adapter ports `IBlobStore` and `IFileScanner` (malware); opt-in in the host (ADR-0059)|
|`Moderato.Files.FileSystem`|File storage in directories (local, one server)|
|`Moderato.Mail.Abstractions` · `Moderato.Mail`|`IMail` builder, `IMailTemplate`, `MailSender`, `IMailTransport` · sending: current text, language, sender profiles, throttling per tenant and provider; opt-in (ADR-0070)|
|`Moderato.Notifications.Abstractions` · `Moderato.Notifications` · `.Messaging` · `.Inbox` · `.Mail` · `.Push` · `.AspNetCore`|Notification types in code, `INotifications` builder, channel port · routes with tenant limits and user choices, dispatching, summary mails, one-click unsubscribe, action links; app inbox with read state, archive, retention and its endpoints; mail channel with summary mails; web push channel; opt-in (ADR-0071)|
|`Moderato.WebPush`|Encrypts, signs (VAPID) and sends web push messages; no packages besides .NET; the push channel uses it (ADR-0071)|

## Level 2: integrations that bind a technology
Edge packages that map to HTTP depend on `Moderato.AspNetCore.Endpoints` (metadata, module group) and `Moderato.Localization` (translated problems).

|Package|Contents|Depends on|
|-|-|-|
|`Moderato.AspNetCore.Endpoints`|`IEndpoint`, `IModuleWithEndpoints`, `MapModules`, `MapQuery`, permissions, header metadata|`Modularity`, `Contracts`|
|`Moderato.AspNetCore.ProblemDetails` · `.ETags` · `.Idempotency` · `.Auditing` · `.MultiTenancy` · `.OpenApi`|One concern each (problems, ETag/If-Match/PATCH, `Idempotency-Key`, `.AuditedRead`, user + tenant resolution, OpenAPI 3.2)|ASP.NET Core, `.Endpoints`/`Localization`|
|`Moderato.AspNetCore.Mcp`|Tools and resources of the modules for AI clients over MCP, a permission per tool (ADR-0067); opt-in|`.Endpoints`, `.MultiTenancy`, `Modularity`, MCP C# SDK|
|`Moderato.Units.AspNetCore`|The unit of the request (path or own resolver), links into a unit, the lists of the breadcrumb (ADR-0065); opt-in|`Units`, `.Endpoints`, `Localization`|
|`Moderato.AspNetCore.Identity`|App users + logins on the BFF session: sign-in policies, `IAppUserResolver`, one role source, role providers, role refresh, persona sign-in (ADR-0036); opt-in in the host|`.Bff`|
|`Moderato.AspNetCore.Bff`|Cookie BFF of `@moderato-dev/shell`: OIDC code flow + PKCE, `/bff/*`, `X-CSRF` rule; opt-in in the host (not in a layer package)|ASP.NET Core OpenIdConnect, `.MultiTenancy`, `.Endpoints`|
|`Moderato.AspNetCore.Bff.SqlServer`|The BFF session store in SQL Server (keyed `IDistributedCache`, table `bff.Sessions`; ADR-0047); opt-in in the host|`.Bff`, Microsoft SQL Server cache|
|`Moderato.EntityFrameworkCore`|`AddModuleDbContext`: a module's DbContext on its connection string, else `Default`; clean-up of the framework tables|EF Core (SQL Server), `Modularity`|
|`Moderato.EntityFrameworkCore.Outbox` · `.Concurrency` · `.MultiTenancy` · `.Auditing` · `.StronglyTypedValues` · `.Idempotency` · `.Querying`|One concern each|EF Core (SQL Server)|
|`Moderato.Files.EntityFrameworkCore` · `Moderato.Files.AspNetCore`|File records, malware scan, pick-up, audited downloads, cleanup · upload endpoints, download result; opt-in in the module (not in a layer package)|EF Core (SQL Server), `.Files`, `.Auditing`, `.Messaging` · `.Files.Abstractions`|
|`Moderato.Units.EntityFrameworkCore`|`IsOwnedBy<TUnit>()`: key column, filter and save guard per unit, lists over units (ADR-0065); opt-in|EF Core, `Units`, `.MultiTenancy`|
|`Moderato.Migrations`|FluentMigrator runner per module (`ModuleMigrations`, `ModuleVersionTable`) and the framework tables per schema; for `<M>.Database.Migrations` and the Migrator, never the host|FluentMigrator (SQL Server)|
|`Moderato.Http`|Token `DelegatingHandler` base, resilience defaults, trace/tenant propagation|`Microsoft.Extensions.Http.Resilience`, `Context`|
|`Moderato.Hosting`|The web host: `AddModeratoDefaults`, `AddModeratoRateLimits` (calls per user and per application), `AddModeratoBearer`, `UseModerato` (the pipeline in its order; eject list on its page; ADR-0051). Composes the level-2 integrations, as an app does; only web hosts reference it|`ServiceDefaults`, `AspNetCore.*` (not `.Bff`), `Auditing`, `Localization`, `Settings`, ASP.NET Core JwtBearer|
|`Moderato.ServiceDefaults`|OpenTelemetry, per-request log buffering, health, `ValidateOnBuild`, limits, headers, CORS (no Aspire, no service discovery)|ASP.NET Core, OpenTelemetry, `Messaging`, `Jobs`|
|`Moderato.Jobs.Hangfire` · `Moderato.Messaging.AzureServiceBus`|Job adapter (Hangfire) · transport (Azure Service Bus)|Hangfire · Azure Service Bus SDK|
|`Moderato.Files.AzureBlob` · `Moderato.Files.S3`|File storage in Azure Blob Storage, scanned by Defender · Amazon S3 and compatible|Azure.Storage.Blobs · AWSSDK.S3|
|`Moderato.Settings.AzureKeyVault`|Secret store of the secret settings (ADR-0058); opt-in in the host|`Settings`, Azure Key Vault SDK|
|`Moderato.Testing`|`AssertSuccess`, `AssertFailure().Is<T>()`, `AssertRaised<T>()`|xUnit v3 assert|
|`Moderato.Testing.Integration`|`TestSqlServer` (`MODERATO_TEST_SQL` → Testcontainers → fail), `ApiFixture`, test sign-in, HTTP assertions|Testcontainers, ASP.NET Core testing|
|`Moderato.Testing.Integration.EntityFrameworkCore`|`SchemaAssert`: the migrated schema vs the EF Core model (ADR-0005); `UnitAssert`: every entity declares its unit|EF Core (SQL Server)|
|`Moderato.Testing.Integration.Mcp`|Tests of the tools for AI clients: MCP client in memory, `AssertAnswer`, `AssertError`, the committed tool list and its budget (ADR-0067); only in an app with MCP|`.Testing.Integration`, `AspNetCore.Mcp`|
|`Moderato.Testing.Architecture`|Reflection-based layer, module and API rules (no external library)|—|

## Level 3: modules
|Package|Contents|
|-|-|
|`Moderato.Modules.Audit.Contracts` · `Moderato.Modules.Audit` · `.Migrations`|Reusable audit module (ADR-0004): `QUERY /api/moderato/audit/records` types · the module · its migrations (for the app's Migrator); the wire contract it consumes lives in `Auditing.Primitives`|
|`Moderato.Modules.Settings` · `.Migrations`|Optional settings module (ADR-0058): platform and tenant values, audited; secrets encrypted in its database (opt-in) · its migrations (for the app's Migrator)|
|`Moderato.Modules.Identity.AccountMail`|Opt-in: forgot password and email change by mail for local accounts; invitations by mail ([page](Moderato.Modules.Identity.AccountMail.md))|
|`Moderato.Modules.Identity.TwoFactor` · `Moderato.Modules.Identity.Passkeys`|Opt-in, local accounts: a second step with an authenticator app and the ways back the app chooses ([page](Moderato.Modules.Identity.TwoFactor.md)) · passkeys, as the sign-in or as the second step ([page](Moderato.Modules.Identity.Passkeys.md))|
|`Moderato.Modules.Identity.Contracts` · `Moderato.Modules.Identity` · `.Migrations`|Identity module (ADR-0062): the app users, logins and roles in ASP.NET Core Identity on EF Core, schema `identity`; users per tenant or one pool; accounts of the BFF's `local` sign-in; publishes app user events · its migrations (for the app's Migrator)|
|`Moderato.Modules.Files` · `.Migrations`|Central files module (ADR-0059): keeps the file records of the listed modules, cleans up every night · its migrations|
|`Moderato.Mail.Templates` · `Moderato.Mail.AspNetCore`|Markdown mails with sandboxed Fluid placeholders in a code-owned master layout, building blocks, model contracts · the one-click unsubscribe endpoint (ADR-0070)|
|`Moderato.Mail.Smtp` · `Moderato.Mail.AzureCommunication`|Mail providers, one chosen by the app: SMTP (MailKit, Mailpit in dev) · Azure Communication Services (managed identity) (ADR-0070)|
|`Moderato.Mail.Messaging` · `Moderato.Modules.Mail` · `.Migrations`|Queues mail through a module's outbox, encrypted (Data Protection) · central mail module (ADR-0070): send job with retries, list of failed mails, schema `mail` · its migrations|
|`Moderato.Modules.MailTemplates` · `.Migrations`|Optional: admins change the Markdown text of mails per language, platform and tenant, with versions, preview and test mail (ADR-0070) · its migrations|
|`Moderato.Modules.NotificationTemplates` · `.Migrations`|Optional: admins change the Markdown text of notifications per type, channel and language, platform and tenant, with versions and preview (ADR-0071) · its migration|[page](Moderato.Modules.NotificationTemplates.md)|
|`Moderato.Modules.Platform.Contracts` · `Moderato.Modules.Platform` · `.Migrations`|Platform module: wire types and permissions · dead letters of messages and jobs: list, content, replay, discard, host command `dead-letters` · its migrations (for the app's Migrator)|
|`Moderato.Modules.Tenants.Contracts` · `Moderato.Modules.Tenants` · `.Migrations`|Tenant module (ADR-0064): `ITenantCreator` and wire types · tenants in the database: create, rename, suspend, release a slug · its migrations (for the app's Migrator)|
|`Moderato.Modules.AuthorizationServer` · `.KeyVault` · `.Migrations`|The app as its own OAuth 2.1 authorization server (ADR-0066), on OpenIddict: applications (`IApplications`) connect as a user of the app, with permission groups; AI products register themselves; `RequireAccessToken()` · its certificates from Azure Key Vault · its migrations (for the app's Migrator)|

## Layer packages (bundles, outside the levels)
One per module project; multitenancy and unit packages come through `ModeratoMultiTenancy` and `ModeratoUnits`, not the bundles.

|Package|Includes|
|-|-|
|`….Domain.Shared`|Results, StronglyTypedValues (+generator), Localization.Generators|
|`….Domain`|`Layer.Domain.Shared` + Domain|
|`….Contracts`|Results, StronglyTypedValues (+generator), Contracts|
|`….Application`|Results, Context, Authorization, `Auditing`/`Jobs`/`Messaging`/`Settings.Abstractions`, Localization|
|`….Api`|`AspNetCore.*` (Endpoints, ProblemDetails, OpenApi, ETags; not Bff) + `Idempotency.AspNetCore`, `Auditing.AspNetCore`|
|`….Infrastructure.EfCore`|`EntityFrameworkCore` + `.*` (Concurrency, Outbox, Querying) + `StronglyTypedValues.EntityFrameworkCore`, `Auditing.EntityFrameworkCore`, `Idempotency.EntityFrameworkCore`, Messaging|
|`….Module`|Modularity, Messaging, Jobs, Auditing, Settings, Localization|
|`….Host`|Modularity (+generator), ServiceDefaults, Context, Auditing, Messaging + InProcess, Jobs + InMemory|
|`….Testing`|all `Testing.*` + xunit.v3|

## JavaScript (`src/web/packages`)
|Package|Contents|
|-|-|
|`@moderato-dev/tsconfig` · `eslint-config`|Strict TS; strict-type-checked, Prettier compat, `curly`, `max-lines` 150, one component per file, tests select by test id, feature boundaries; roles `library`, `feature`, `ui-adapter`, `app`, `node`, `e2e`|
|`@moderato-dev/api`|Fetch mutator of the generated client (ProblemDetails, idempotency key, `ifMatch`), query scope, `useApiMutation`, `moderato-api` generator (orval)|
|`@moderato-dev/ui-contracts` · `ui-tailwind`|Component contracts, bound to an adapter at build time (`moderatoUi`, `/vite`); reference adapter (Tailwind tokens, BEM CSS modules)|
|`@moderato-dev/ui-markdown-contracts` · `ui-markdown`|Optional UI module: Markdown and Mermaid diagrams, safe for text of anyone (ADR-0060)|
|`@moderato-dev/account`|Sign-in pages at `/account`, a bundle of their own (`moderatoAccount`, `/vite`; `connectSteps`, `/connect`)|
|`@moderato-dev/shell`|Shell building blocks: BFF auth, routing, forms, error boundaries|
|`@moderato-dev/module-audit`|Screen of the audit module: the audit log ([page](Moderato.Modules.Audit.md#screen))|
|`@moderato-dev/i18n`|ICU via FormatJS, typed keys, Vite type generator, locale validator|
|`@moderato-dev/generators`|`turbo gen moderato-feature`|
|`@moderato-dev/ui-story-tests` · `storybook-tailwind` (not published)|Every story in Chromium, light and dark: axe + approved screenshot (ADR-0060) · one Storybook of all components on the public site (ADR-0016)|
|`@moderato-dev/size-budget`|Gzipped bundle budgets that fail the build|
|`@moderato-dev/module-identity`|Screens of the identity module: the users an administrator manages, one page per user, and the roles with their permissions as a tree ([page](Moderato.Modules.Identity.md#screen))|
|`@moderato-dev/module-authorization-server`|Applications, connections and personal keys for admins and on the account page, and which AI products may connect ([page](Moderato.Modules.AuthorizationServer.Screens.md))|
|`@moderato-dev/module-mail-templates`|Screens for admins to change the texts of mails ([page](Moderato.Modules.MailTemplates.md#screens))|
|`@moderato-dev/module-notification-templates`|Screens for admins to change the texts of notifications per channel ([page](Moderato.Modules.NotificationTemplates.md#screens))|
|`@moderato-dev/module-platform`|Screen of the platform module for the platform administrator: dead letters ([page](Moderato.Modules.Platform.md#screen))|
|`@moderato-dev/module-tenants`|Screens of the tenant module for the platform administrator ([page](Moderato.Modules.Tenants.md#screens))|

Reusable business modules: `Moderato.Modules.<Name>.*`. `IModule` lives in `Moderato.Modularity`.
