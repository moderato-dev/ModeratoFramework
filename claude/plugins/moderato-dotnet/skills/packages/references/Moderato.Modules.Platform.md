# Moderato.Modules.Platform

The platform module: what the operators of an app need that belongs to no business module. Today the dead letters of messages and jobs (list, content, replay, discard); later health, backlog and job status, and a backend aggregator for microservices. Host scoped, for platform administrators only. Optional.

## Install
1. `<PackageReference Include="Moderato.Modules.Platform" />` in the host.
2. `builder.AddPlatformModule(...)` ([below](#configure)); with messaging, the audit module and, for the jobs, a job adapter.
3. Migration: `.AddPlatform()` in the app's Migrator ([Moderato.Modules.Platform.Migrations](Moderato.Modules.Platform.Migrations.md)).
4. Audit: add `PlatformModule.ModuleName` to `AuditedModules(...)` ([Moderato.Modules.Audit](Moderato.Modules.Audit.md)).
5. Give the permissions of [Moderato.Modules.Platform.Contracts](Moderato.Modules.Platform.Contracts.md) to platform roles only; `content` apart from `read`.
6. Screen: npm package `@moderato-dev/module-platform` ([below](#screen)).

## Use
```csharp
// Host (src/dotnet/Modules/Platform/Moderato.Modules.Platform.Tests/Fixtures/PlatformApp.cs)
builder.AddPlatformModule(platform => platform.UseSqlServerConnectionString("Platform", fallbackName: "Default"));
```
The module takes every `IDeadLetters` ([Moderato.Messaging.Abstractions](Moderato.Messaging.Abstractions.md): EF outbox of each module, Service Bus, in-memory) and the `IDeadJobs` of the job adapter ([Moderato.Jobs.Abstractions](Moderato.Jobs.Abstractions.md)) that the host registers.

|Endpoint (`/api/moderato/platform`)|Permission|Result|
|-|-|-|
|`QUERY /dead-letters`|`platform.dead-letters.read`|200 `PagedResult<DeadLetterListItem>`: kind, type, time, error, attempts, source, tenant; never the content; `kind`, `search` in type and source|
|`QUERY /dead-letters/content` `{kind, id}`|`platform.dead-letters.content`|200 `DeadLetterContentResponse` (full error and body); 404; the view is audited before the answer|
|`POST /dead-letters/replay` `{kind, id}`|`platform.dead-letters.replay`|204; 404 `platform.dead-letter-not-found` when handled already; audited|
|`POST /dead-letters/discard` `{kind, id}`|`platform.dead-letters.discard`|204; 404; audited|

## Host command
```csharp
// Program.cs of the host
if (args is [DeadLettersCommand.Name, .. var rest])
    return await DeadLettersCommand.RunAsync(app.Services, rest, Console.Out, CancellationToken.None);
```
`dead-letters list` prints one line per dead letter (no content); `dead-letters replay <message|job> <id>` replays one. Exit 0 done, 1 not found, 2 wrong arguments.

## Screen
`@moderato-dev/module-platform` (en, nl, fr, de): `platformFeature` and `platformMessages` at `/platform/dead-letters`, menu entry with `platform.dead-letters.read`. Replay and discard ask for confirmation; without `platform.dead-letters.content` the row says which right is missing instead of offering the content.

## Configure
No defaults: `AddPlatformModule` throws `InvalidOperationException` until the database is chosen: `UseSqlServer(connectionString)` · `UseSqlServerConnectionString(name, fallbackName?)`; schema `platform` (only its outbox, which carries the audit records).

## Behaviour
|Case|Result|
|-|-|
|Caller with a tenant|403 `tenancy.platform-user-required`, whatever the permissions|
|Error in the list|Cut before the first `:`, quote, bracket, `=` or line break, at most 100 characters: an error text can repeat field values. The full text is part of the content|
|Content|Own permission; recorded `audit.platform.dead-letter-content-viewed` (who, which message; subject `dead-letter`); no record, no content|
|Replay and discard|`[OnlyInApp]` use cases ([critical actions](../../../../moderato-engineering/skills/security/references/critical-actions.md)): no tool for AI clients, no endpoint takes an access token. Audited `audit.platform.dead-letter-replayed` and `.discarded`|
|Replay|In the tenant of the message or job, handled once also when two administrators replay at the same moment (the second gets 404)|
|Several stores|An ID belongs to one store; each is asked in turn|

## Rules
- [Moderato.Messaging.Abstractions](Moderato.Messaging.Abstractions.md) · [Moderato.Jobs.Abstractions](Moderato.Jobs.Abstractions.md) · [Moderato.Modules.Audit](Moderato.Modules.Audit.md)
- Not covered yet: dead letters of other hosts (microservices), health and backlog screens.
