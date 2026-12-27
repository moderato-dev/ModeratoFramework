# Moderato.AspNetCore.ProblemDetails

Every error response as RFC 9457 Problem Details: domain errors via `ToOk`/`ToCreated`/`ToNoContent` and `Problems` (over `IProblemFactory`; translated `detail`, `code`, `parameters`), validation and binding failures (400), unexpected exceptions (generic 500), and bodiless statuses (401/403/404/405/415). Builds on ASP.NET Core's `AddProblemDetails`, `AddValidation`, `UseExceptionHandler`, `UseStatusCodePages`.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.ProblemDetails" />` (or via `Moderato.Layer.Api`)
2. Host: `services.AddModeratoProblemDetails(o => o.ErrorTypeBaseUri = new("https://docs.example.com/errors/"))` (idempotent; adds `AddModeratoLocalization`, `AddProblemDetails`, `AddValidation`).
3. Pipeline: `UseRequestLocalization(...)` first (the culture is an AsyncLocal: problems written by `UseExceptionHandler`/`UseStatusCodePages` only see a culture set outside them; so the request's own signals, e.g. `Accept-Language`), then `app.UseModeratoProblemDetails()` (= `UseExceptionHandler().UseStatusCodePages()`), then `UseAuthentication()`/`UseAuthorization()` explicitly so 401/403 pass through it. Banking: `tests/Banking/src/Banking.Host/Program.cs`.

## Types
|Type|Use|
|-|-|
|`IProblemFactory`|`IResult From<TError>(TError domainError)` (status by error kind); `IResult Create<TError>(TError domainError, int statusCode)` (400–599, an override); `IResult Validation<TError>(TError domainError, string field, params string[] otherFields)` (400, `errors[field]`). Both also take `string field, params string[] otherFields`: what the rule is about, as the path in the request (`Name`, `Zones[1].Name`). `TError`: a `DomainError` or a union of them (`DomainError.From`)|
|`ResultHttpExtensions`|On `Task<Result<…>>`: `ToOk(error?)` 200, `ToCreated(routeName, ok => routeValues, error?)` 201 + `Location`, `ToNoContent(error?)` 204, `ToResult(ok => IResult, error?)`; an error → `error(e)` when given, else `Problems.From(e)`|
|`Problems`|`From`, `Create`, `Validation` as results: resolve `IProblemFactory` from `RequestServices` when written, so an endpoint needs no factory parameter|
|`ModeratoProblemDetailsOptions`|`ErrorTypeBaseUri`, `IsExceptionDetailIncluded`|
|`ProblemMembers`|Extension member names: `code`, `messageKey`, `parameters`, `fieldErrors`, `traceId`, `exception`|

## Use
```csharp
// One expression: success → typed result, error → problem by kind; the override names the field (MOD0103 allows this catch-all arm).
app.MapPost("/customers/{customerId}/accounts", ([FromRoute] CustomerId customerId, [FromBody] OpenAccountRequest request,
    [FromServices] OpenAccountHandler handler, CancellationToken cancellationToken) =>
        handler.HandleAsync(new OpenAccountCommand(customerId, request), cancellationToken).ToCreated(
            "GetAccount",
            ok => new { accountId = ok.AccountId },
            error => error switch
            {
                AccountErrors.InvalidName e => Problems.Validation(e, nameof(OpenAccountRequest.Name)),
                _ => Problems.From(error),
            }));
```

`Problems.From(new AccountErrors.MaxReached(Actual: 5, Maximum: 5))` (a `RuleViolationError`) with `Accept-Language: nl`:
```json
{
  "type": "https://docs.example.com/errors/accounts.max-reached",
  "title": "Unprocessable Entity",
  "status": 422,
  "detail": "Maximaal 5 rekeningen; u hebt er 5.",
  "code": "accounts.max-reached",
  "messageKey": "accounts.max-reached",
  "parameters": { "actual": 5, "maximum": 5 },
  "traceId": "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01"
}
```

## Behaviour
|Case|Response|
|-|-|
|`From(error)`|`NotFoundError` 404, `InvalidReferenceError` 422, `StateConflictError` 409, `RuleViolationError` 422, `InvalidError` 400, `ConcurrencyError` 409, `StaleVersionError` 412 (only `If-Match` causes it); otherwise as `Create`. An error without a kind: `ArgumentException` (500)|
|`Create(error, status)`|`status`; `type` = base URI + code (no base URI: RFC 9110 section link); `detail` in `CurrentUICulture`|
|`Validation(error, field)`|400; `errors[field]` = translated detail; same extension members|
|A problem about fields (`Validation`, `From(e, field)`, data annotations, a value object in the body)|`fieldErrors`: `[{ "field": "Zones[1].Name", "messageKey": "halls.zone-taken", "parameters": {…}, "detail": "…" }]`, one entry per message; same field names as `errors`|
|Data annotations in `fieldErrors`|`messageKey` `validation.required`, `.too-long`, `.too-short` (`maximum`, `minimum`), `.too-many`, `.too-few`, `.out-of-range`, `.email`, else `.invalid`; `detail` translated (en, nl, fr, de). An own `ErrorMessage` or attribute: only `detail`. `errors` keeps the .NET text|
|Data annotations fail (body, `[AsParameters]`, parameters)|400, `errors` keyed by CLR path (`Name`, `Holders[1].Email`); contracts in other assemblies too|
|Invalid value object in a JSON body (`ValueObjectJsonException`)|400 validation problem: `errors[<json path without $.>]` (`buyer.email`) = the error's translation, plus `code`, `messageKey`, `parameters`; System.Text.Json stops at the first invalid field|
|Invalid JSON / wrong type / missing `required` member|400, key `$` or `$.name`, fixed message: no input, position or type names echoed; the same in Development, which adds `exception`|
|Unexpected exception|500 with `type`, `title`, `status`, `traceId` only; `exception` (type, message, stack) only in Development|
|`BadHttpRequestException`|Its own status (400, 413, ...), same shape|
|401/403/404/405/415 without body|Problem Details with that status (status code pages)|
|Problem with only a `code` (and `parameters`) through `IProblemDetailsService` (ETags, Idempotency, MultiTenancy)|`detail` translated from the code (kept when no translation), `messageKey`, `parameters`, `type`: same shape as `Create`|
|`AddModeratoProblemDetails` twice|Registered once|

### Language
- Language = `CultureInfo.CurrentUICulture`, set by ASP.NET Core's `UseRequestLocalization` (query `culture`, cookie, then `Accept-Language`; first supported culture wins).
- Fallback: parent culture (`nl-BE` → `nl`), then the default culture; a key missing in that language takes the base language (`Moderato.Localization`); a code with no translation at all keeps the written `detail`.
- Translated: `detail` (and `errors[field]` of `Validation`) from the error code with its `parameters`. `title` stays the status reason phrase; `code`, `messageKey`, `parameters` never change, so a client can translate itself.
- Applies to every problem with a code, also those written by a middleware (tenant resolution, idempotency): `UseRequestLocalization` must come before them (Install, step 3). Test: `TranslatingCodedProblems`.

Validation runs before endpoint filters (ASP.NET Core's validation filter). ASP.NET Core's validation generator only sees endpoints and types of the compilation that calls `AddValidation`; this package adds a reflection resolver for data annotations on types from any assembly (cached per type; DI services and `[FromServices]` are skipped).

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`ErrorTypeBaseUri`|`null`|Base of `type`: `{base}/{code}`; `null` = RFC 9110 link per status|
|`IsExceptionDetailIncluded`|`null`|`null` = Development only; `true`/`false` force it|

## Rules
- [Results and errors](../../dotnet-backend/references/results-and-errors.md)
- [API: validation](../../dotnet-backend/references/api.md)
- [Example: endpoints](../../dotnet-backend/references/example-application-api.md)
- ADR-0002 (union errors), ADR-0009 (localization contract)
