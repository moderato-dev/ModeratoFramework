# Moderato.Idempotency.Abstractions

For store adapters (Infrastructure): the idempotency store port `IIdempotencyStore` and its key, request, response and claim types (ADR-0021, ADR-0042). No ASP.NET Core: a store (`Moderato.EntityFrameworkCore.Idempotency`) exists without the HTTP runtime ([Moderato.AspNetCore.Idempotency](Moderato.AspNetCore.Idempotency.md)).

## Install
1. Arrives with `Moderato.AspNetCore.Idempotency` and `Moderato.EntityFrameworkCore.Idempotency`; reference it directly only to write a store.
2. Nothing to register: types only.

## Use
```csharp
Task<IdempotencyClaim> BeginAsync(IdempotencyRequest request, CancellationToken cancellationToken);   // Claimed | Completed(response) | InFlight | KeyReused
Task CompleteAsync(IdempotencyKey key, IdempotentResponse response, CancellationToken cancellationToken);
Task AbandonAsync(IdempotencyKey key, CancellationToken cancellationToken);
// IdempotencyRequest(Key, RequestHash, ExpiresAt) · IdempotencyKey(Guid? tenantId, UserId?, Endpoint, Key).Id = 64 hex (PK)
// IdempotentResponse(StatusCode, IReadOnlyDictionary<string,string> Headers, ReadOnlyMemory<byte> Body)
```

|Type|Meaning|
|-|-|
|`IIdempotencyStore`|`BeginAsync` claims the key in the store's unit of work; `CompleteAsync` stores the response and commits; `AbandonAsync` drops the claim and the change|
|`IdempotencyKey`|Tenant, user, endpoint and header value; `Id` = SHA-256 of all four (64 hex, the storage key)|
|`IdempotencyRequest` · `IdempotentResponse`|The claim input (key, request hash, expiry) · the stored response|
|`IdempotencyClaim` · `IdempotencyClaimStatus`|`Claimed`, `Completed(response)`, `InFlight`, `KeyReused`|

## Rules
- Store sequence and contract tests: [Moderato.AspNetCore.Idempotency](Moderato.AspNetCore.Idempotency.md) (Store resolution and sequence).
