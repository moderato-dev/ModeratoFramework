# Moderato.AspNetCore.OpenApi

The OpenAPI 3.2 document the frontend client is generated from, on `Microsoft.AspNetCore.OpenApi`, plus the Scalar UI: typed IDs as primitives, XML `<summary>`/`<example>` from ASP.NET Core's own XML comment generator, Problem Details with the Moderato members, `QUERY` operations, paging defaults, and the schema-property list for the example convention test.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.OpenApi" />` (or via `Moderato.Layer.Api`)
2. Host: `services.AddOpenApi("v1")` (ASP.NET Core's; the XML comment generator intercepts that call in the host project, so the Moderato method cannot make it; start-up fails without it) then `services.AddModeratoOpenApi()` (after modules register their `IStronglyTypedValueCatalog`s, order does not matter) and `app.MapModeratoOpenApi()` (`/openapi/v1.json`, `/scalar/v1`).
3. Contract projects: `<GenerateDocumentationFile>true</GenerateDocumentationFile>` (Moderato.Sdk sets it; the host gets the `.xml` of project references and Moderato packages as generator input).

## Types
|Type|Use|
|-|-|
|`ModeratoOpenApiServiceCollectionExtensions`|`AddModeratoOpenApi(string documentName = "v1", Action<OpenApiOptions>? configure = null)`; name must be lowercase|
|`ModeratoOpenApiEndpointRouteBuilderExtensions`|`MapModeratoOpenApi()`: `MapOpenApi()` + `MapScalarApiReference()`; the Scalar page sends its own CSP (its scripts run by a nonce per request), every other page keeps the host's|
|`OpenApiDocuments`|`GetAsync(services, documentName, ct)` → `OpenApiDocument`; `GetJsonAsync(...)` → JSON in the configured version; `SchemaProperties(document)`|
|`OpenApiSchemaProperty`|`(Schema, Property, HasExample)`|
|`BuildTimeDocument`|`IsGenerating`: true while `dotnet build` writes the document (entry assembly `GetDocument.Insider`)|

## Use
```csharp
// Contract: summary → description, example → typed example, annotations → constraints
public sealed record OpenAccountRequest
{
    /// <summary>The name the customer gives the account.</summary>
    /// <example>Holiday savings</example>
    [Required, MaxLength(50), RegularExpression("^[A-Za-z ]+$")]
    public required string Name { get; init; }

    /// <summary>The branch that manages the account.</summary>
    /// <example>12</example>
    public BranchNumber? Branch { get; init; }   // "type": ["integer", "null"], "format": "int32"
}

// Host
builder.Services.AddModeratoProblemDetails();
builder.Services.AddModeratoEndpoints();
builder.Services.AddOpenApi("v1");
builder.Services.AddModeratoOpenApi();
builder.AddModule<BankingModule>();
var app = builder.Build();
app.UseModeratoProblemDetails();
app.MapModules();
app.MapModeratoOpenApi();
```

Convention test (`Moderato.Testing.Architecture`):
```csharp
var document = await OpenApiDocuments.GetAsync(factory.Services, cancellationToken: ct);
ApiConventions.EveryContractPropertyHasAnExample(
    OpenApiDocuments.SchemaProperties(document).Select(p => new SchemaProperty(p.Schema, p.Property, p.HasExample)));
```

`OpenApiDocuments.ETagResponses(document)` feeds `ApiConventions.ETagResponsesCarryAVersion(...Select(r => new ETagResponse(r.Operation, r.HasVersion)))`: every response with an `ETag` header has an integer `version` in its body.

## Drift check (CI)
Host `.csproj`:
```xml
<PackageReference Include="Microsoft.Extensions.ApiDescription.Server" PrivateAssets="all" />
<PropertyGroup>
  <OpenApiDocumentsDirectory>$(MSBuildProjectDirectory)/openapi</OpenApiDocumentsDirectory>
</PropertyGroup>
```
`dotnet build` starts the host with a mock server (module `Install` included) and writes `openapi/<HostProject>.json`. Settings only a deployed host has are missing there: `AddModeratoOpenApi` skips the start-up validation of options (every `ValidateOnStart`: required secrets, `Moderato:Http:Clients:<name>:BaseAddress`) during that run; other start-up work (reading a secret store, connecting) checks `BuildTimeDocument.IsGenerating` itself. CI: `dotnet build -c Release && git diff --exit-code -- '**/openapi/*.json'`; the frontend generates its client from that file.

## Behaviour
|Case|Document|
|-|-|
|Version|`"openapi": "3.2.0"` (ASP.NET Core 11 default); `OpenApiVersion = OpenApi3_1` gives 3.1.2 from `OpenApiDocuments.GetJsonAsync`; build-time generation (`Microsoft.Extensions.ApiDescription.Server`) writes 3.2 regardless (aspnetcore#65801)|
|`MapQuery` endpoint|3.2: a `query` operation with `requestBody`; 3.1: under `x-oai-additionalOperations.QUERY`|
|Route parameter no handler parameter binds (`/{id}/upload`)|In the document as a required string|
|Typed ID (`long`/`int`/`Guid`/`string`) in body, route or query|`integer` int64 / `integer` int32 / `string` uuid / `string`; inline, no component; nullable adds `null`|
|`/// <example>` on a property (any assembly)|`examples: [...]`, parsed as JSON unless the schema is a string; `<example>null</example>` is JSON `null`|
|`/// <summary>` on a contract type or property|`description`; a line break (also `<para>`) becomes a space, so rewrapping the source keeps the document (and the generated client)|
|Property of another component type|No example needed (it has its own component); description stays on the component|
|Data annotations|`maxLength`, `pattern`, `minimum`/`maximum`, `required` (ASP.NET Core native)|
|Numbers|`integer`/`number` only; ASP.NET's `["integer","string"]` + pattern (from `AllowReadingFromString`) removed|
|`ProducesProblem`/`ProducesValidationProblem`|`application/problem+json`; `ProblemDetails` and `HttpValidationProblemDetails` get `code`, `messageKey`, `parameters`, `traceId`, an example on every member|
|`IRequestHeaderMetadata` (`RequireIfMatch`, `RequireIdempotencyKey`, `ProducesETag`)|Header parameter (`required`, description), once per name|
|`IResponseHeaderMetadata`|Header on the named responses (none: 2xx and 304): `ETag`, `Idempotent-Replayed`, `Retry-After` (409)|
|`[AsParameters] PageRequest`|`Page`/`PageSize` optional with `default` 1/25; other non-nullable properties optional too (the host fills in the initializer value); each query parameter gets its property's summary and example|
|Endpoint name (`WithName`)|`operationId`; the HEAD operation of a GET + HEAD endpoint (`MapGetAndHead`) gets `Head` + the name without `Get` (`GetSeat` → `HeadSeat`)|
|Two contract types with one simple name (two modules' `TicketType`)|Building the document fails naming both types: rename one (module prefix) or set `CreateSchemaReferenceId` in `configure`|
|`SchemaProperties`|Every component property, ordered; a `$ref`, or a list or map of one, counts as having an example|

Descriptions and examples (types, properties, query parameters, endpoint summaries) are ASP.NET Core's own XML comment generator; Moderato.Sdk wires its inputs (`InterceptorsNamespaces`, the XML docs of project references and Moderato packages only: a third-party contract package needs its own `AdditionalFiles` entry for its `.xml`).

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`documentName`|`v1`|Document and route name|
|`configure`|none|`OpenApiOptions` after the Moderato ones: `AddDocumentTransformer` (title, servers, security), `OpenApiVersion`|

## Rules
- [API: OpenAPI](../../dotnet-backend/references/api.md)
- [Convention tests](../../dotnet-testing/references/convention-tests.md)
- [Example: contracts](../../dotnet-backend/references/example-application-api.md)
