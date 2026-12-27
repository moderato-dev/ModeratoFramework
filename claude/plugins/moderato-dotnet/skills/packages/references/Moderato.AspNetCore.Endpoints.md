# Moderato.AspNetCore.Endpoints

Minimal API glue for modules: one class per endpoint (`IEndpoint`), endpoints per module under the route prefix the host mounts it at (`MapModules`, `ModuleRoutes`), the HTTP `QUERY` verb, paging defaults for `[AsParameters]`, permission policies, typed IDs in JSON, and an endpoint catalog for convention tests.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.Endpoints" />` (or via `Moderato.Layer.Api`)
2. Web host: `services.AddModeratoEndpoints()` (`AddAuthorization`; JSON options `RespectRequiredConstructorParameters` and `RespectNullableAnnotations`, so an absent or `null` non-nullable contract member is a 400; strongly typed values need no JSON registration: generated `[JsonConverter]`), then after the pipeline: `app.MapModules()`.
3. Module `Install`: `services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog).AddPermissions(BankingPermissions.All)`.

## Types
|Type|Use|
|-|-|
|`IEndpoint`|`static abstract void Map(IEndpointRouteBuilder app)`: one class per use case; handler inline, binding explicit (MOD0801/MOD0802)|
|`IModuleWithEndpoints`|`void MapEndpoints(IEndpointRouteBuilder app)`; implemented next to `IModule`|
|`EndpointRouteBuilderExtensions`|`Map<TEndpoint>()` (chains), `MapQuery(pattern, handler)`, `MapModules()`|
|`PageDefaults.WithPageDefaults()`|Missing `[AsParameters]` `PageRequest` query values get the property's initial value: initializers, and the default of any other non-nullable value type (a `bool` filter), which ASP.NET Core would otherwise require (bodiless 400) (MapModules applies it per module)|
|`PermissionServiceCollectionExtensions.AddPermissions`|`AddPermissions(params IEnumerable<string>)`: one policy per permission, name = permission; `AddAuthorizationCore` only, so a worker host installs the module too. Also the default `IUnitAccess` ([Moderato.Units.Abstractions](Moderato.Units.Abstractions.md))|
|`PermissionOptions`|`ClaimType` (default `permission`), `Permissions` (all registered, ordered); `SetEffect(PermissionEffect, …)` / `EffectOf(…)`: whether it reads, changes or destroys, told to AI clients; `AddRequest<T>(services)`: roles on a unit also count for a protocol that authorizes with its own request (MCP)|
|`AnyPermissionEndpointConventionBuilderExtensions`|`RequireAnyPermission(params string[])`: authenticated user with at least one of them (claim `ClaimType`); anonymous 401, none 403. Two `RequireAuthorization(p)` calls require both|
|`AcceptAccessTokenEndpointConventionBuilderExtensions`|`AcceptAccessToken()`: next to the session also an access token of the app's [authorization server](Moderato.Modules.AuthorizationServer.md); `RequireAccessToken()`: only that token. Without that module only what the app's own scheme signs in. Every other endpoint refuses a token. On an endpoint with an `[OnlyInApp]` handler: `InvalidOperationException` when the endpoints are built|
|`SignInRequirement` · `RequireSignIn(…)` · `RequireRecentSignIn(maxAge)`|A stronger or more recent sign-in for an endpoint or group ([how](Moderato.AspNetCore.Bff.SignInRequirements.md)); needs the BFF, else the endpoint fails|
|`NoSignInServiceCollectionExtensions.AddModeratoNoSignIn`|App without user sign-in (`--auth none`, ADR-0036): one default scheme that never signs in; challenge 401, forbid 403, both Problem Details. Without a scheme an anonymous call to a protected endpoint fails with 500. Allow-anonymous endpoints are unaffected|
|`ISignInPipeline`|How a sign-in package plugs into `UseModerato()` ([Moderato.Hosting](Moderato.Hosting.md)): `UseAfterAuthentication(app)` (middleware right after `UseAuthentication()`), `UseAfterAuthorization(app)` (right after `UseAuthorization()`), `MapEndpoints(app)` (its endpoints; returns the builder `MapModules()` mounts on). One per host; the BFF's comes with `AddModeratoBff()`|
|`ModuleEndpointMetadata`|`ModuleName` on every endpoint of a module|
|`OpenedByBrowserMetadata`|A `GET` the browser opens itself (link, image), which cannot send `X-CSRF`: `.WithMetadata(OpenedByBrowserMetadata.Instance)`. File downloads carry it; add it to an own export, never to a `GET` that changes something|
|`ModuleRoutes`|`DefaultPrefix(module)` (`/api/<kebab>`, `ModuleName.ToKebabCase`; an `IFrameworkModule` `/api/moderato/<kebab>`), `ConfigurationKey(name)` (`Moderato:Modules:<name>:RoutePrefix`), `Prefix(module, configuration)`; `ApiPrefix`, `FrameworkPrefix`|
|`EditableItemsMetadata`|Marker: the list's items are edited one by one; OpenAPI extension `x-moderato-editable-items` (`ProducesEditableItems()` in ETags)|
|`IRequestHeaderMetadata` · `IResponseHeaderMetadata` · `ResponseHeaderMetadata`|Headers an endpoint reads or answers with; packages attach them (ETags, Idempotency), the OpenAPI document reads them. Response statuses: empty = 2xx and 304|
|`EndpointCatalog.Describe(IServiceProvider)`|`IReadOnlyList<EndpointInfo>`: `Name`, `HttpMethod`, `Route`, `ResponseType`, `IsList`, `Module`|

## Use
```csharp
// Inline lambda, a binding source on every parameter (MOD0801/MOD0802); route value is the typed ID (IParsable)
public sealed class GetCustomerEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/customers/{customerId}", ([FromRoute] CustomerId customerId, [FromServices] GetCustomerHandler handler,
            CancellationToken cancellationToken) =>
            handler.HandleAsync(new GetCustomerQuery(customerId), cancellationToken).ToOk())
           .WithName("GetCustomer")
           .RequireAuthorization(BankingPermissions.AccountsRead);
}

// HTTP QUERY with a JSON body: complex searches
public sealed class EligibleCustomersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/customers/eligible-for-account", async ([FromBody] EligibleCustomersQuery query,
            [FromServices] EligibleCustomersHandler handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)))
           .WithName("EligibleCustomersForAccount");
}

// The module: the framework makes the group, the module lists its endpoints
public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    public string Name => "banking";

    public void Install(IServiceCollection services, IConfiguration configuration) => services
        .AddStronglyTypedValues(TestsStronglyTypedValues.Catalog)   // the generated catalog of the module's IDs
        .AddPermissions(BankingPermissions.All);

    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<GetCustomerEndpoint>()
        .Map<EligibleCustomersEndpoint>();
}

// Host
builder.Services.AddModeratoEndpoints();
builder.AddModule<BankingModule>();
var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapModules();
```

Permissions are plain constants (`public const string AccountsOpen = "banking.accounts.open"`, `<module>.<area>.<action>`, ADR-0039) plus `All`; nested classes (`BankingPermissions.Accounts.Open`) trip CA1034.

## Behaviour
|Case|Result|
|-|-|
|`MapModules()`|Per `IModuleWithEndpoints`, in registration order: group at `ModuleRoutes.Prefix` (`customerCare` → `/api/customer-care`; the audit module, an `IFrameworkModule`, → `/api/moderato/audit`), tag `CustomerCare`, `ModuleEndpointMetadata` (also picks the module's idempotency store), page defaults|
|`Moderato:Modules:banking:RoutePrefix` = `/back-office/banking` · `""`|Mounted there · at the root (a service behind a gateway); not a literal absolute path → `InvalidOperationException` at `MapModules`|
|Two modules on the same or a nested prefix · an app module at or under `/api/moderato`|`InvalidOperationException` naming the `RoutePrefix` keys|
|A location to the module's own endpoint|`TypedResults.CreatedAtRoute(value, "GetCustomer", new { customerId })`: absolute URL with the mounted prefix; never a written path|
|`MapModules()` without `AddModule` (no modules yet)|Maps nothing|
|`MapQuery`|`QUERY` only (other verbs 405); body bound like POST; empty body with nullable parameter → `null`|
|`[AsParameters] PageRequest`, `page`/`pageSize` absent|`1` / `25` (initializers), not `0`|
|`RequireAuthorization("banking.accounts.open")`|Unauthenticated 401; no `permission` claim with that value 403|
|`AddPermissions` for an existing policy name|Existing policy kept|
|Typed ID in route/query|Bound via `IParsable`; invalid → 400|
|Typed ID in JSON|Primitive (`42`, `"0193…"`), not `{ "value": … }`|
|`EndpointCatalog.Describe`|Route `/api/banking/customers/{customerId}`; `ResponseType` = lowest 2xx typed response; `IsList` = paged parameter; excluded-from-description endpoints skipped|

Convention test input (`Moderato.Testing.Architecture`): `EndpointCatalog.Describe(factory.Services).Select(e => new EndpointDescriptor(e.Name, e.HttpMethod, e.Route, e.ResponseType, e.IsList))`.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`PermissionOptions.ClaimType`|`permission`|Claim checked by permission policies; matches `Moderato.Testing.Integration` test users|
|`Moderato:Modules:<moduleName>:RoutePrefix`|`/api/<module>`|Where the host mounts that module (ADR-0044)|

## Rules
- [API](../../dotnet-backend/references/api.md)
- [Platform: authorization](../../dotnet-backend/references/platform.md)
- [Example: endpoints](../../dotnet-backend/references/example-application-api.md)
- [Convention tests](../../dotnet-testing/references/convention-tests.md)
- ADR-0001 (explicit module wiring), ADR-0044 (route prefixes)
