# API

## Endpoints
- Minimal APIs; one `public sealed class XEndpoint : IEndpoint` per use case in `<M>.Api/<Area>/` with `public static void Map(IEndpointRouteBuilder app)`; the handler is an inline lambda in `Map*` (MOD0801) and every parameter names its source: `[FromRoute]`, `[FromQuery]`, `[FromBody]`, `[FromHeader]`, `[FromServices]`, `[AsParameters]` (MOD0802; `CancellationToken`, `HttpContext`, `ClaimsPrincipal`, `IfMatchVersion` need none). The answer is one expression: `handler.HandleAsync(...).ToOk()` / `.ToCreated(routeName, ok => routeValues)` / `.ToNoContent()` / `.ToResult(ok => ...)`, errors as Problem Details by kind ([results-and-errors.md](results-and-errors.md)). The module lists them: `MapEndpoints(app) => app.Map<A>().Map<B>()`; Routes are relative: the host mounts the module (`MapModules()`, `/api/banking`; framework modules `/api/moderato/<x>`; `Moderato:Modules:<module>:RoutePrefix` overrides, ADR-0044). A location to an own endpoint: `.ToCreated("GetAccount", ok => new { accountId = ok.AccountId })` (or `TypedResults.CreatedAtRoute`), never a written path.
- Declare `WithName`, `WithSummary`, `RequireAuthorization(permission)`, every response (`Produces…`, `ProducesProblem(StatusCodes.*)`). Map every error explicitly ([results-and-errors.md](results-and-errors.md)); return `TypedResults` or the result helpers.
- Typed IDs in route parameters (`CustomerId customerId`, bound via `IParsable`; invalid → 400); no route constraints.
- Permissions (ADR-0039): `<module>.<area>.<action>`, kebab-case, flat constants in `<M>.Application.Contracts` (`BankingPermissions.AccountsOpen = "banking.accounts.open"`) plus `All`. Granularity is the module's choice: default one per use case (the feature template); coarser per area (`manage`/`read`) only in an app module whose roles never split them; a framework module always one per use case or action. Modules ship permissions, never roles; `services.AddPermissions(BankingPermissions.All)` makes each a policy. Nested classes trip CA1034. Composite policies in `<M>.Api` (`BankingPolicies`). An endpoint open to several permissions: `.RequireAnyPermission(a, b)` (two `RequireAuthorization` calls require both). Also for other programs: `.AcceptAccessToken()` ([authorization server](../../packages/references/Moderato.Modules.AuthorizationServer.md)). The endpoint keeps only the whole-endpoint permission (OpenAPI shows it). Object-level checks (ADR-0049) live in the handler: a user is checked, a message or job is a system actor and passes within its tenant (ADR-0068). It loads the resource, then `authorization.CanAsync(user.Principal, order, OrderOperations.Read)` ([Moderato.Authorization](../../packages/references/Moderato.Authorization.md)); the rule is one `<Resource>AuthorizationHandler : AuthorizationHandler<OperationAuthorizationRequirement, <Resource>>` in `<M>.Application` (`HasPermission`, `FindUserId`), registered in `Install` as `IAuthorizationHandler`. A resource of one owner (an order) is for the owner or the back office (manage permission): anyone else gets 404, not 403, so existence does not leak. A list for buyers returns only the caller's own rows (the handler sets the owner filter from `ICurrentUser`).
- Code: [example-application-api.md](example-application-api.md).

## Host pipeline
`Program.cs` of the web host = one line per part, then `app.UseModerato()` ([Moderato.Hosting](../../packages/references/Moderato.Hosting.md), ADR-0051): `builder.AddPlatform()`, `.AddSignIn()`, `.Add<App>Modules()`, `.AddModeratoModules()`, in this order: the audit reads the modules registered before it. Each part is a file in `<App>.Host/Setup/` with one line per capability:
<!-- snippet: host-one-line-per-capability -->
```csharp
// Banking.Host/Program.cs
builder.AddModeratoDefaults(HostSettings.Cultures);   // platform, HTTP edge, current user (Moderato.Hosting)
builder.AddModeratoRateLimits(limits => limits.CountPerServer());   // or .CountWith(...): one count over all servers
builder.AddModeratoMultiTenancy(tenants => tenants    // tenants from configuration
    .UseClaim()                                        // the tenant of the token
    .UsePath("/t/{tenant}"));                          // or of the URL: /t/acme/accounts
// Authentication:Schemes:Bearer; the cookie BFF: builder.AddModeratoBff()
builder.AddModeratoBearer();
```
- Capabilities: `AddModeratoMultiTenancy(...)` with its [tenant resolvers](../../packages/references/Moderato.MultiTenancy.AspNetCore.md#choose-the-resolvers); sign-in: `AddModeratoBff()` (cookie BFF, `Moderato.AspNetCore.Bff`, [security skill](../../../../moderato-engineering/skills/security/SKILL.md)) or `AddModeratoBearer()` or `Services.AddModeratoNoSignIn()`; switch = change that line (+ package). Where: `Platform.cs` = defaults, rate limits, multi-tenancy, units, messaging, jobs, frontend; `SignIn.cs` = tenant and identity module, BFF or bearer, AI clients; `<App>Modules.cs` = `AddReferencedModules()` and the app's own services and endpoints; `ModeratoModules.cs` = settings, audit, mail, OpenAPI documents.
- `UseModerato()` builds the pipeline in its order for what was registered; never hand-write it. To change the order, eject: the exact list and the reasons are in [Moderato.Hosting](../../packages/references/Moderato.Hosting.md), What UseModerato does.

## OpenAPI
- One OpenAPI 3.2 document per module (`/openapi/<module>.json`, `/scalar/<module>`; `<module>` = its kebab-case name) and a combined `v1` for consumers outside the app (ADR-0031). Example on every property (`/// <example>`), data annotations for constraints; descriptions and examples come from the native XML comment generator, so `AddOpenApi` is called in the host project (`Setup/ModeratoModules.cs`), after the last module (start-up fails otherwise):
<!-- snippet: openapi-documents -->
```csharp
// Banking.Host/Program.cs — One document per module and a combined one, after the last module. AddOpenApi is called here, in the host project: the native XML comment generator intercepts it.
builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));
```
- Written at build to `<Host>/openapi/`: `<module>.json` and the combined `<Host>.json`; commit all, delete the file of a removed module. The build starts the host with a mock server, so deployed-only settings are missing: option validation (`ValidateOnStart`) is skipped by `AddModeratoOpenApi`; your own start-up work (secret store, connections) checks `BuildTimeDocument.IsGenerating` or is lazy.
- Names: the endpoint name is the `operationId` (HEAD of `MapGetAndHead` becomes `Head<Name>`); a schema is the simple type name, unique within its module (a collision fails the build naming both types). Two modules may each have a `TicketType`; the combined document prefixes the module (`CatalogTicketType`).
- Enums are strings on the wire: `[JsonConverter(typeof(JsonStringEnumConverter<T>))]` on each enum in `Domain.Shared` or `Application.Contracts`; the document then lists the names. `EnumsAreStringsOnTheWire()` checks every enum a contract carries; no global converter: jobs, messages and other hosts would not have it. Test one request with the name as JSON text: a test that sends the C# enum also passes with numbers.
- Error records must not have a parameter named `Code` (it hides `DomainError.Code`, MODL003): use `EnteredCode`.
- A JSON Patch `test` compares the serialized text: a client sends the value exactly as it read it (a `DateTimeOffset` re-formatted with `:O` fails with 409). CI: `dotnet build -c Release`, `git add --intent-to-add -- '<Host>/openapi'`, `git diff --exit-code -- '<Host>/openapi'` (a new module's file counts too); the frontend generates each module's client from its file.
- A response with `ProducesETag()` has an integer `version` property in its body: the frontend sends it as `If-Match` (ADR-0048); convention `ETagResponsesCarryAVersion`. A list whose items the UI edits one by one (PATCH/PUT with `If-Match`) declares it with `.ProducesEditableItems()` (OpenAPI extension `x-moderato-editable-items`): each item (the array, or `items` of a paged result) then needs the integer `version` too.
- Header metadata (`ETag`, `If-Match`, `Idempotency-Key`, `Idempotent-Replayed`, `Retry-After`) comes from `IRequestHeaderMetadata`/`IResponseHeaderMetadata` (`Moderato.AspNetCore.Endpoints`); attached by `ProducesETag()`, `RequireIfMatch()`, `RequireIdempotencyKey()`.

## Validation
- Backend validates everything. Shape → data annotations (400, `ProducesValidationProblem()`); value objects at the edge → `Problems.Validation(e, field)` (400); rules → domain (422).
- Helper endpoints (e.g. uniqueness check) for async form validation, behind the strict rate-limit policy.

## QUERY
Complex searches use HTTP `QUERY` with a JSON body: `app.MapQuery(path, ([FromBody] XQuery query, [FromServices] XHandler handler, CancellationToken ct) => ...)`, request type derives `PageRequest`; response `PagedResult<T>`.

## Paging
- Always; default 25, max 100 (more → 400); out-of-range page → 200 empty list + correct metadata.
- `PagedResult`: items, page, pageSize, totalItems, totalPages. GET lists bind `[AsParameters] <X>Query : PageRequest`.
- Sort: a list the user can sort has `<X>Sort Sort` (enum of the sortable columns, first = default; string converter) and `SortDirection Direction` (`Moderato.Contracts`); never a free column name. GET binds enums by exact name (`?sort=Balance&direction=Descending`), another value → 400.
- Stable default sort per type, unique key as tiebreaker. Offset paging; cursor only with a reason.

## Concurrency
- Aggregate `Version` → strong `ETag`. Read: `MapGetAndHead(...).ProducesETag()`, `.ToResult(x => TypedResults.Ok(x).WithETag(x.Version, context))` (304 on `If-None-Match`, no body on HEAD).
|Update style|Rule|
|-|-|
|PUT + `If-Match` (default)|`.RequireIfMatch()`, parameter `IfMatchVersion expected` (binds itself); missing 428, malformed 400; handler returns `StaleVersionError` (412) before changing anything; save conflict `ConcurrencyConflictError` (409)|
|PATCH (JSON Patch)|Operations `test` + `replace` only: a `test` of the original value before every `replace`; a list is one field (`test` + `replace` the whole list); `add`/`remove`/`move`/`copy` → 400. `ApplyWithTests` → failing test 409 listing fields; patched model re-validated by the domain (422); no `If-Match`: the version read with the patch model guards the save (409)|

## Idempotency
- Create endpoints and others a client may retry: `.RequireIdempotencyKey()` (a 201 without it: MOD0804; `Idempotency-Key: "<key>"`, a quoted string of 1–255 ASCII, IETF draft 09). Key + request hash + response commit in the use case's transaction ([reliability.md](reliability.md)).
- Stored and replayed: 2xx and the final business answers 404, 410, 422. Not stored (a retry runs again): 400, 409/412/429, 5xx. So a 409/412 never sticks to a key.
- The module's store is picked by `MapModules()`; outside Development the host refuses to start without one.

## Audit
`.Audited("audit.accounts.opened", (OpenAccountRequest request) => new() { ["accountName"] = request.Name })` on every write endpoint (MOD0803); the author chooses the parameters (no personal data unless chosen). Details: [audit.md](audit.md).

## Limits
- Strict request timeout, max body size, graceful shutdown from `Moderato.ServiceDefaults`; relax per endpoint (`WithMaxRequestBodySize`, `WithLongRequestTimeout`).

Versioning: per project, not standardised.
