# Moderato.Auditing.AspNetCore

Audited reads on endpoints (ADR-0004): `.AuditedRead(...)` runs the handler inside an audit scope, only where the policy audits reads. A write begins its scope in the handler: [Moderato.Auditing.Abstractions](Moderato.Auditing.Abstractions.md).

## Install
1. `<PackageReference Include="Moderato.Auditing.AspNetCore" />` (or via `Moderato.Layer.Api`)
2. Host: `services.AddModeratoAuditing()` ([Moderato.Auditing](Moderato.Auditing.md)); no middleware.

## Use
A read (source: Banking `GetAccountEndpoint`):

<!-- snippet: audited-read -->
```csharp
// Banking.Api/Accounts/GetAccountEndpoint.cs — A scope only when the module's policy sets the entity to Reads; fail-closed; names the ids shown
.AuditedRead(
    "audit.accounts.viewed",
    "banking",
    "account",
    (AccountId accountId) => new() { ["accountId"] = accountId.ToString() },
    (AccountResponse account) => [account.AccountId.ToString()])
```

```csharp
// A list: one record for the action, with the ids that were shown (result = Ok(value) or the object)
app.MapGet("/statements", ...)
   .AuditedReadShowing("audit.statements.listed", "banking", "statement", (StatementPage page) => page.Items.Select(i => i.Id.ToString()));
```

Fail-closed: the record is stored in the module's outbox, in its own small transaction, before the response is returned; if that fails the call fails (error, no data; also for an export or an AI client). One record per action, never per row: scope key, who, application, channel and `shownIds`. Convention test: `AuditedReadConvention.FindUnaudited(endpoints, policy, new Dictionary<Type, (string, string)> { [typeof(StatementDto)] = ("banking", "statement") })` must be empty.

## Behaviour
|Case|Result|
|-|-|
|Request|A scope of category `Read` begins before the handler; current (AsyncLocal) while it runs|
|Handler returns or throws|Scope disposed; the result is written after it|
|Scopes the handler begins|Children (`ParentId`); events and jobs carry the scope ID (context carrier)|
|Key not `audit.<something>`|`ArgumentException` when mapping|
|`TArgument` not exactly once among the arguments|`InvalidOperationException` naming the type|
|`AuditedRead`, entity level below `Reads`|No filter at all (decided when the endpoint is built)|
|`AuditedRead`, level `Reads`|Handler runs, then `IAuditRecorder` (keyed by module) `.RecordCurrentScopeAndSaveAsync` before the result is returned; failure = failed call, no data|

Why a lambda, not route-value names or reflection: the author decides what is audited (personal data stays out unless chosen), values stay typed (`AuditValue`: long ≠ text), renames are compile errors, nothing is reflected per request.

Endpoint metadata: `AuditedMetadata` (`Key`), for convention tests and documentation.

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md) · ADR-0004
