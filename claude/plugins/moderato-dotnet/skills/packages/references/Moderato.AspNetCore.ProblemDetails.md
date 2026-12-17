# Moderato.AspNetCore.ProblemDetails

Every error response as RFC 9457 Problem Details: domain errors via `IProblemFactory` (translated `detail`, `code`, `parameters`), validation and binding failures (400), unexpected exceptions (generic 500), and bodiless statuses (401/403/404/405/415). Builds on ASP.NET Core's `AddProblemDetails`, `AddValidation`, `UseExceptionHandler`, `UseStatusCodePages`.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.ProblemDetails" />` (or via `Moderato.Layer.Api`)
2. Host: `services.AddModeratoProblemDetails(o => o.ErrorTypeBaseUri = new("https://docs.example.com/errors/"))` (idempotent; adds `AddModeratoLocalization`, `AddProblemDetails`, `AddValidation`).
3. Pipeline: `UseRequestLocalization(...)` first (the culture is an AsyncLocal: problems written by `UseExceptionHandler`/`UseStatusCodePages` only see a culture set outside them; so the request's own signals, e.g. `Accept-Language`), then `app.UseModeratoProblemDetails()` (= `UseExceptionHandler().UseStatusCodePages()`), then `UseAuthentication()`/`UseAuthorization()` explicitly so 401/403 pass through it. Banking: `tests/Banking/src/Banking.Host/Program.cs`.

## Types
|Type|Use|
|-|-|
|`IProblemFactory`|`IResult From<TError>(TError domainError)` (status by error kind); `IResult Create<TError>(TError domainError, int statusCode)` (400–599, an override); `IResult Validation<TError>(TError domainError, string field)` (400, `errors[field]`). `TError`: a `DomainError` or a union of them (`DomainError.From`)|
|`ModeratoProblemDetailsOptions`|`ErrorTypeBaseUri`, `IsExceptionDetailIncluded`|
|`ProblemMembers`|Extension member names: `code`, `messageKey`, `parameters`, `traceId`, `exception`|

## Use
```csharp
// The boundary names the field; every other error by its kind (MOD0103 allows this one catch-all arm).
private static async Task<IResult> HandleAsync(long customerId, OpenAccountRequest request,
    OpenAccountHandler handler, IProblemFactory problems, CancellationToken cancellationToken)
{
    var result = await handler.HandleAsync(customerId, request, cancellationToken);
    return result.Match(
        ok => TypedResults.CreatedAtRoute(ok, "GetAccount", new { accountId = ok.AccountId }),
        error => error switch
        {
            InvalidAccountNameError e => problems.Validation(e, nameof(OpenAccountRequest.Name)),
            _ => problems.From(error),
        });
}
```

`problems.From(new MaxAccountsReachedError(Actual: 5, Maximum: 5))` (a `RuleViolationError`) with `Accept-Language: nl`:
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
|Data annotations fail (body, `[AsParameters]`, parameters)|400, `errors` keyed by CLR path (`Name`, `Holders[1].Email`); contracts in other assemblies too|
|Invalid value object in a JSON body (`ValueObjectJsonException`)|400 validation problem: `errors[<json path without $.>]` (`buyer.email`) = the error's translation, plus `code`, `messageKey`, `parameters`; System.Text.Json stops at the first invalid field|
|Invalid JSON / wrong type / missing `required` member|400, key `$` or `$.name`, fixed message: no input, position or type names echoed|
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
