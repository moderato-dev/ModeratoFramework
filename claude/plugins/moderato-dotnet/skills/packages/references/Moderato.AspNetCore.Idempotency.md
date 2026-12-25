# Moderato.AspNetCore.Idempotency

`Idempotency-Key` for create endpoints (ADR-0021): the same request again gets the stored response without a second effect; the key, request hash and response commit in the same transaction as the business change. The store port `IIdempotencyStore` lives in [Moderato.Idempotency.Abstractions](Moderato.Idempotency.Abstractions.md); an in-memory store is included.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Idempotency" />` (or via `Moderato.Layer.Api`)
2. `services.AddModeratoIdempotency()` (also registers the problem translations) plus a store: a module's database store ([Moderato.EntityFrameworkCore.Idempotency](Moderato.EntityFrameworkCore.Idempotency.md)), or `.AddInMemoryIdempotencyStore()` (tests, development).
3. `app.UseModeratoIdempotency()` after `UseAuthorization()`, directly before the endpoints (order: [Moderato.AspNetCore.MultiTenancy](Moderato.AspNetCore.MultiTenancy.md)).

## Use
```csharp
app.MapPost("/customers/{customerId:long}/accounts", ([FromRoute] long customerId, [FromBody] OpenAccountRequest request, ...) => ...)
   .Audited("audit.accounts.opened", (OpenAccountRequest request) => new() { ["accountName"] = request.Name })
   .RequireIdempotencyKey();

// Endpoints mapped by MapModules() use their module's store (keyed by module name) automatically; elsewhere name it
var banking = app.MapGroup("/banking").WithIdempotencyStore("banking");

// Tests: send the same key twice (Moderato.Testing.Integration)
request.WithIdempotencyKey("8e03978e-40d5-43e8-bc93-6894a57f9324");
```

## Behaviour
|Case|Result|
|-|-|
|No `Idempotency-Key`|400 `idempotency.key-missing`; handler not run|
|Key not one RFC 9651 String (`"8e03978e-…"`, quotes included, `\"` and `\\` escaped; parameters refused) of 1–255 printable ASCII, or sent twice|400 `idempotency.key-invalid`|
|First request|Handler runs; response buffered, stored (if storable), then sent|
|Same key, same method + path + query + body bytes|Stored status, `Content-Type`, `Content-Language`, `Location`, `ETag`, body; `Idempotent-Replayed: true`; handler not run|
|Same key, other request|422 `idempotency.key-reused`|
|Same key while the first runs|409 `idempotency.in-flight`, `Retry-After: 1`|
|Handler throws|Claim abandoned (transaction rolled back); a retry runs again|
|Scope|Tenant (`ITenantContext`) + user (`ICurrentUser`, else the `NameIdentifier` claim) + method and route pattern|
|Expiry|`Retention` (24 h) from the first request (`TimeProvider`); then the key is new|
|`.RequireIdempotencyKey()` without the middleware|`InvalidOperationException` when the endpoint runs|

Header and answers follow [draft-ietf-httpapi-idempotency-key-header-09](https://datatracker.ietf.org/doc/html/draft-ietf-httpapi-idempotency-key-header-09). The clients of the framework quote the key themselves: `@moderato-dev/api`, `WithIdempotencyKey` (Moderato.Http, Moderato.Testing.Integration).

Stored and replayed: 2xx (the effect happened) and the handler's final business answers 404, 410, 422 (nothing changed; a retry of the same attempt keeps its answer instead of succeeding later). Not stored, so a retry runs again and the transaction is rolled back: 400 (shape; the client may fix the body under the same key), 409/412/429 (transient conflicts), 5xx (rolled back, safe to retry), anything else.

## Problem types
Each problem has its own `type` URI and a header `Link: <type>; rel="describedby"`: the row below, or `ErrorTypeBaseUri` + code when the app sets it ([Moderato.AspNetCore.ProblemDetails](Moderato.AspNetCore.ProblemDetails.md)).
|Code|Status|What the client does|
|-|-|-|
|<a id="idempotency.key-missing"></a>`idempotency.key-missing`|400|Send a new key per attempt to create (a UUID), quoted|
|<a id="idempotency.key-invalid"></a>`idempotency.key-invalid`|400|Quote the key; at most 255 characters; one header|
|<a id="idempotency.key-reused"></a>`idempotency.key-reused`|422|A new key for a new request; the same body for a retry|
|<a id="idempotency.in-flight"></a>`idempotency.in-flight`|409|Retry the same request after `Retry-After`|

## Store resolution and sequence
The port ([Moderato.Idempotency.Abstractions](Moderato.Idempotency.Abstractions.md)) is resolved per request from `RequestServices`: keyed by `WithIdempotencyStore(key)`; else, on an endpoint of `MapModules()`, keyed by the module name when the module registered one; else unkeyed, so a database store shares the module's scoped DbContext with the handler. Outside Development the start fails (`InvalidOperationException`, after the server started) when an idempotent `MapModules()` endpoint's module has no keyed store: the unkeyed fallback would not commit with the module's changes. Sequence of a database store (EF Core):

1. `BeginAsync`: on the module DbContext begin a transaction (read committed); delete the row of `Key.Id` if `ExpiresAt <= now`; INSERT the pending row (`Id`, tenant, user, endpoint, key, `RequestHash`, `ExpiresAt`, no response) with a short lock timeout.
   - Inserted → `Claimed`; the transaction stays open.
   - Duplicate key (a committed row) → read it: other hash → `KeyReused`, else `Completed(response)`.
   - Lock timeout (another transaction's uncommitted insert) → `InFlight`, whatever its body.
   - Every outcome but `Claimed` rolls back and ends the transaction: the middleware calls nothing else.
2. The handler's `SaveChangesAsync` (aggregate, outbox, audit records) joins that transaction.
3. `CompleteAsync`: write status, headers (JSON) and body to the row, save, COMMIT: change + record visible together. Called with `CancellationToken.None` (the handler ran).
4. `AbandonAsync`: ROLLBACK (pending row and business change) and clear the change tracker.
5. Crash, lost connection or scope disposed before 3/4: the database rolls the transaction back; no row is left; a retry claims anew. No lease or pending expiry needed.
6. Expired rows count as absent; delete them in batches (recurring job).
- A retrying execution strategy (`EnableRetryOnFailure`) does not allow this user transaction; the client's retry with the same key is the retry. Call `IOutboxSignal` after the commit in step 3.
- Proof: derive `TransactionalIdempotencyStoreContract` (shared source `tests/Shared/IdempotencyContract/**`, fixture `ITransactionalIdempotencyStoreFixture`); the in-memory store passes `IdempotencyStoreContract`.

`InMemoryIdempotencyStore`: thread-safe singleton, no transactions (abandon drops the claim only), lost on restart.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`IdempotencyOptions.Retention`|24 h|Key lifetime from the first request; positive (validated on start)|
|`IdempotencyOptions.InFlightRetryAfter`|1 s|`Retry-After` of the 409 (seconds, rounded up)|
|`IdempotencyOptions.ReplayedHeaders`|`Content-Type`, `Content-Language`, `Location`, `ETag`|Headers stored with the response|

Endpoint metadata for OpenAPI: `IdempotencyKeyMetadata` (`IRequestHeaderMetadata`; describes the format, the fingerprint = SHA-256 of method, path, query and body, and the configured `Retention`), response headers `Idempotent-Replayed` (2xx, 404, 410, 422), `Retry-After` (409) and `Link` (400, 409, 422) (`ResponseHeaderMetadata`), `ProducesProblem(409/422)`. Problem codes: `IdempotencyProblemCodes`, translated (en, nl, fr, de) by Moderato.AspNetCore.ProblemDetails when registered.

## Rules
- [ADR-0021](../../../../../../docs/adr/0021-backend-reliability.md) · [API: idempotency](../../dotnet-backend/references/api.md)
