# Moderato.Layer.Api

Everything a module's `<M>.Api` endpoints need: endpoint conventions and the HTTP concerns (problem details, OpenAPI, ETags, idempotency, tenant resolution, audit scopes).

## Install
1. `<PackageReference Include="Moderato.Layer.Api" />` in `<M>.Api` (brings the `Microsoft.AspNetCore.App` framework reference).
2. Each part's host registration stays in the host (`AddModeratoProblemDetails`, `AddModeratoIdempotency`, ...): see the part's doc.

## Use
```xml
<!-- Banking.Api.csproj -->
<PackageReference Include="Moderato.Layer.Api" />
<ProjectReference Include="../Banking.Application/Banking.Application.csproj" />
```

|Part|Why here|
|-|-|
|[Moderato.AspNetCore.Endpoints](Moderato.AspNetCore.Endpoints.md)|`IEndpoint`, `MapQuery`, `IModuleWithEndpoints`; brings `Moderato.Modularity`|
|[Moderato.AspNetCore.ProblemDetails](Moderato.AspNetCore.ProblemDetails.md)|`Result` → RFC 9457|
|[Moderato.AspNetCore.OpenApi](Moderato.AspNetCore.OpenApi.md)|OpenAPI documents|
|[Moderato.AspNetCore.ETags](Moderato.AspNetCore.ETags.md)|`ETag` / `If-Match`|
|[Moderato.Idempotency.AspNetCore](Moderato.Idempotency.AspNetCore.md)|`Idempotency-Key`|
|[Moderato.MultiTenancy.AspNetCore](Moderato.MultiTenancy.AspNetCore.md)|Tenant from the request; added by `ModeratoMultiTenancy=true` (Moderato.Sdk), not bundled|
|[Moderato.Auditing.AspNetCore](Moderato.Auditing.AspNetCore.md)|Audit scope per endpoint|

## Rules
- [API](../../dotnet-backend/references/api.md)
