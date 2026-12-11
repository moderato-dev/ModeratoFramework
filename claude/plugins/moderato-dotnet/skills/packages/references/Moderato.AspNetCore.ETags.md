# Moderato.AspNetCore.ETags

Optimistic concurrency over HTTP: the aggregate version as a strong `ETag`, `HEAD` and 304 on reads, `If-Match` on `PUT` (428/400/412), and JSON Patch with a `test` per changed field (409 naming the fields).

## Install
1. `<PackageReference Include="Moderato.AspNetCore.ETags" />` (or via `Moderato.Layer.Api`)
2. `services.AddModeratoETags()`: the translations (en, nl, fr, de) of its problems and errors. Problems go through ASP.NET Core's `IProblemDetailsService` (`AddProblemDetails()`, or Moderato.AspNetCore.ProblemDetails, which translates them).

## Use
```csharp
// GET + HEAD in one endpoint (ASP.NET Core answers HEAD on a MapGet route with 405)
app.MapGetAndHead("/accounts/{accountId:guid}", HandleAsync)
   .RequireAuthorization(BankingPermissions.Accounts.Read)
   .Produces<AccountResponse>().ProducesETag().ProducesProblem(404);

// ETag = version; If-None-Match match → 304 without body; HEAD → headers only
ok => Results.Ok(ok).WithETag(ok.Version, context)

// PUT: If-Match required; the expected version is a typed parameter, the handler compares it
app.MapPut("/accounts/{accountId:guid}", RenameAsync).RequireIfMatch();

private static async Task<IResult> RenameAsync(Guid accountId, RenameAccountRequest request, IfMatchVersion expected,
    RenameAccountHandler handler, IProblemFactory problems, HttpContext context, CancellationToken cancellationToken) =>
    (await handler.HandleAsync(new AccountId(accountId), request, expected.Version, cancellationToken)).Match(
        ok => Results.Ok(ok).WithETag(ok.Version, context),
        error => error switch
        {
            StaleVersionError e => problems.Create(e, 412),          // expected.Version != aggregate.Version
            ConcurrencyConflictError e => problems.Create(e, 409),   // changed between load and save
            ...
        });

// PATCH: current values → patch model → ApplyWithTests → handler (rules → 422)
app.MapPatch("/accounts/{accountId:guid}", async (Guid accountId, JsonPatchDocument<AccountPatch> patch, ...) =>
{
    var current = await reader.GetPatchModelAsync(new AccountId(accountId), cancellationToken);   // AccountPatch + version
    var patched = patch.ApplyWithTests(current.Model);
    if (patched.IsFailure)
        return patched.Error switch
        {
            PatchConflictError e => problems.Create(e, 409),   // parameter fields: ["/name"]
            InvalidPatchError e => problems.Create(e, 400),    // path, reason
        };
    return (await handler.HandleAsync(new AccountId(accountId), patched.Value, current.Version, cancellationToken)).Match(...);
});
```

Client side of PATCH: `[{"op":"test","path":"/name","value":"Checking"},{"op":"replace","path":"/name","value":"Savings"}]`, content type `application/json-patch+json`.

## Types
|Type|Meaning|
|-|-|
|`VersionETag`|The one format: `From(long)` → `"42"` (strong); `TryParse` reads exactly one strong version tag|
|`WithETag(version, context)`|On `IResult`: sets `ETag`; GET/HEAD + matching `If-None-Match` → 304; HEAD → body dropped|
|`MapGetAndHead(pattern, handler)`|`MapMethods` with GET and HEAD|
|`ProducesETag()`|`Produces(304)` + `ETagMetadata` (`IResponseHeaderMetadata` `ETag`, `IRequestHeaderMetadata` `If-None-Match`)|
|`RequireIfMatch()`|Filter: missing 428, not one version tag 400; `IfMatchMetadata` (`IRequestHeaderMetadata`); `ProducesProblem(412/428)`|
|`IfMatchVersion`|Parameter bound from `If-Match`: `Version`. Without `.RequireIfMatch()`: `InvalidOperationException`|
|`ApplyWithTests(current)`|On `JsonPatchDocument<T>`: `Result<T, PatchError>`; returns a patched copy|
|`PatchConflictError(Fields)` · `InvalidPatchError(Path, Reason)`|`patch.conflict` (409) · `patch.invalid` (400); union `PatchError`|
|`ETagProblemCodes`|`precondition.if-match-required` (428), `precondition.if-match-invalid` (400)|

## Behaviour
|Case|Result|
|-|-|
|`If-None-Match` = current, a list containing it, `W/"7"` for `"7"`, or `*`|304, `ETag`, no body (weak comparison, RFC 9110)|
|`If-None-Match` on PUT/POST|Ignored; `ETag` set to the new version|
|`If-Match` missing|428 before the handler runs|
|`If-Match` weak, `*`, a list, not a number|400 (we only issue strong version tags)|
|`If-Match` another version|Handler returns its stale-version error → endpoint maps 412|
|Negative version|`ArgumentOutOfRangeException`|
|`replace` without an earlier `test` of the same path or a parent|`InvalidPatchError` `test-missing`|
|`add`, `remove`, `move`, `copy`|`operation-not-supported`: lists are one field (`test` + `replace` the whole list)|
|Unknown path · value the field cannot hold|`path-not-found` · `value-invalid`|
|Failing `test`s|`PatchConflictError` with every failing path, in document order; nothing applied|

## JSON Patch: supported pattern
- `Microsoft.AspNetCore.JsonPatch.SystemTextJson` 11.0.1 binds the document (`application/json-patch+json`, the app's JSON options, `IEndpointParameterMetadataProvider` for OpenAPI). Its own `ApplyTo` mutates the model in place and does not require `test`s (test `Shows_that_the_library_ApplyTo_alone_ignores_missing_tests`).
- `ApplyWithTests` does not use `ApplyTo`: it serializes the current model with the document's options, evaluates and replaces on the JSON tree, and deserializes a new instance. So typed IDs (their converters), records with `init`/`required` properties and nested records patch like a request body; the input is never changed.
- Patch model = a record with only the patchable fields, filled from the current state; the handler gets the patched model and the version that was read (save conflict → 409). Read-only properties in the model are silently not patched.

## Rules
- [API: concurrency](../../dotnet-backend/references/api.md) · [Status codes](../../dotnet-backend/references/results-and-errors.md)
- `StaleVersionError(Expected, Actual)` lives with the domain errors (Moderato.Results); 412 only on endpoints with `If-Match`.
- Translated keys (`locales/*.json`): `ETagProblemCodes`, `patch.conflict` (`fields`, joined in the text, an array in `parameters`), `patch.invalid` (`path`, `reason`). `concurrency.stale-version` (`expected`, `actual`) is a `Moderato.Localization` text, next to `concurrency.conflict`.
