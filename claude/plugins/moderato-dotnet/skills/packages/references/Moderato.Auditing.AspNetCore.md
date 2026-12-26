# Moderato.Auditing.AspNetCore

Declarative audit scopes on endpoints (ADR-0004): `.Audited("audit.accounts.opened", ...)` runs the handler inside an audit scope with typed parameters bound by an explicit lambda; `.AuditedRead(...)` only where the policy audits reads.

## Install
1. `<PackageReference Include="Moderato.Auditing.AspNetCore" />` (or via `Moderato.Layer.Api`)
2. Host: `services.AddModeratoAuditing()` ([Moderato.Auditing](Moderato.Auditing.md)); no middleware.

## Use
```csharp
// Key only
app.MapPost("/accounts", handler).Audited("audit.accounts.opened");

// Parameters from the endpoint's one argument of that type (body, route value)
app.MapPost("/customers/{customerId:long}/accounts", ([FromRoute] long customerId, [FromBody] OpenAccountRequest request, ...) => ...)
   .Audited("audit.accounts.opened", (OpenAccountRequest request) => new() { ["accountName"] = request.Name });

// Parameters from several arguments: by position
   .Audited("audit.accounts.opened", call => new()
   {
       ["customerId"] = call.GetArgument<long>(0),
       ["accountName"] = call.GetArgument<OpenAccountRequest>(1).Name,
   });

```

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

Category: `Change`, `AuditedRead` = `Read`; an app event that is neither: `.Audited(key, AuditCategory.Custom, ...)`.

## Behaviour
|Case|Result|
|-|-|
|Request|`IAuditScopeFactory.Begin(key, parameters, category)` before the handler; current (AsyncLocal) while it runs|
|Handler returns or throws|Scope disposed; the result is written after it|
|Scopes the handler begins|Children (`ParentId`); events and jobs carry the scope ID (context carrier)|
|Key not `audit.<something>`|`ArgumentException` when mapping|
|`TArgument` not exactly once among the arguments|`InvalidOperationException` naming the type; use the `call =>` overload|
|`AuditedRead`, entity level below `Reads`|No filter at all (decided when the endpoint is built)|
|`AuditedRead`, level `Reads`|Handler runs, then `IAuditRecorder` (keyed by module) `.RecordCurrentScopeAndSaveAsync` before the result is returned; failure = failed call, no data|
|Idempotent replay|No scope: the handler does not run|

Why a lambda, not route-value names or reflection: the author decides what is audited (personal data stays out unless chosen), values stay typed (`AuditValue`: long ≠ text), renames are compile errors, nothing is reflected per request.

Endpoint metadata: `AuditedMetadata` (`Key`, `Category`, `IsRead`), for convention tests ("every write endpoint is audited") and documentation.

## Rules
- [Audit and personal data](../../dotnet-backend/references/audit.md) · ADR-0004
