# Moderato.AspNetCore.OpenApi

The OpenAPI 3.2 documents (one per module, one combined) the frontend client is generated from, on `Microsoft.AspNetCore.OpenApi`, plus the Scalar UI: typed IDs as primitives, XML `<summary>`/`<example>` from ASP.NET Core's own XML comment generator, Problem Details with the Moderato members, `QUERY` operations, paging defaults, and the schema-property list for the example convention test.

## Install
1. `<PackageReference Include="Moderato.AspNetCore.OpenApi" />` (or via `Moderato.Layer.Api`)
2. Host, after the last module: `builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure))`, with `services.AddModeratoOpenApi()` (in `AddModeratoDefaults`) and `app.MapModeratoOpenApi()`: `/openapi/<module>.json` per module, `/openapi/v1.json` combined, `/scalar/<name>`. Write the lambda as shown: ASP.NET Core's XML comment generator only intercepts an `AddOpenApi` call with these arguments in the host project (not `AddOpenApi(name)` with a variable, nor a method group); start-up fails without it. A host without modules: `services.AddOpenApi("v1")` + `services.AddModeratoOpenApi()`.
3. Contract projects: `<GenerateDocumentationFile>true</GenerateDocumentationFile>` (Moderato.Sdk sets it; the host gets the `.xml` of project references and Moderato packages as generator input).

## Types
|Type|Use|
|-|-|
|`ModeratoOpenApiServiceCollectionExtensions`|`AddModeratoOpenApi(string documentName = "v1", Action<OpenApiOptions>? configure = null)`; name must be lowercase. `AddModeratoOpenApiDocuments(Action<string, Action<OpenApiOptions>> addOpenApi)`: the document of each module with endpoints and the combined `v1`; a module added later fails the start|
|`ModeratoOpenApiEndpointRouteBuilderExtensions`|`MapModeratoOpenApi()`: `MapOpenApi()` + `MapScalarApiReference()`; the Scalar page sends its own CSP (its scripts run by a nonce per request), every other page keeps the host's|
|`OpenApiDocuments`|`GetAsync(services, documentName, ct)` → `OpenApiDocument`; `GetJsonAsync(...)` → JSON in the configured version; `SchemaProperties(document)`; `ModuleNames(services)` → the module documents|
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
builder.Services.AddModeratoOpenApi();
builder.AddModule<BankingModule>();
builder.AddModeratoOpenApiDocuments((name, configure) => builder.Services.AddOpenApi(name, configure));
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

`OpenApiDocuments.ETagResponses(document)` feeds `ApiConventions.ETagResponsesCarryAVersion(...Select(r => new ETagResponse(r.Operation, r.HasVersion)))`: every response with an `ETag` header has an integer `version` in its body, and so has each item of an operation with the extension `x-moderato-editable-items` (`ProducesEditableItems()` of ETags; the array, or `items` of a paged result; listed as `<operation> <status> items`).

## Drift check (CI)
Host `.csproj`:
```xml
<PackageReference Include="Microsoft.Extensions.ApiDescription.Server" PrivateAssets="all" />
<PropertyGroup>
  <OpenApiGenerateDocuments>true</OpenApiGenerateDocuments>
  <OpenApiDocumentsDirectory>$(MSBuildProjectDirectory)/openapi</OpenApiDocumentsDirectory>
</PropertyGroup>
```
`dotnet build` starts the host with a mock server (module `Install` included) and writes `openapi/<HostProject>.json` (combined) and `openapi/<module>.json` (Moderato.Sdk renames the tool's `<HostProject>_<module>.json`). The file of a removed module stays: delete it. Settings only a deployed host has are missing there: `AddModeratoOpenApi` skips the start-up validation of options (every `ValidateOnStart`: required secrets, `Moderato:Http:Clients:<name>:BaseAddress`) during that run; other start-up work (reading a secret store, connecting) checks `BuildTimeDocument.IsGenerating` itself. CI: `dotnet build -c Release`, `git add --intent-to-add -- '<Host>/openapi'`, `git diff --exit-code -- '<Host>/openapi'`; the frontend generates each module's client from its file.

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
|Module document|The operations `MapModules` mounted for that module; schemas are the simple type name|
|Combined document (`v1`)|Every operation; a schema of a type under the module's namespace (the module class' namespace without `.Module`), or a generic holding one, starts with the module: `CatalogSeat`, `CatalogPagedResultOfSeat`; shared types (`ProblemDetails`) keep their name|
|Two contract types with one simple name|In two modules: fine. In one module: building the document fails naming both types: rename one or set `CreateSchemaReferenceId` in `configure`|
|`SchemaProperties`|Every component property, ordered; a `$ref`, or a list or map of one, counts as having an example|

Descriptions and examples (types, properties, query parameters, endpoint summaries) are ASP.NET Core's own XML comment generator; Moderato.Sdk wires its inputs (`InterceptorsNamespaces`, the XML docs of project references and Moderato packages only: a third-party contract package needs its own `AdditionalFiles` entry for its `.xml`).

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`documentName`|`v1`|Document and route name|
|`configure`|none|`OpenApiOptions` after the Moderato ones (for every document: `services.ConfigureAll<OpenApiOptions>`): `AddDocumentTransformer` (title, servers, security), `OpenApiVersion`|

## Rules
- [API: OpenAPI](../../dotnet-backend/references/api.md)
- [Convention tests](../../dotnet-testing/references/convention-tests.md)
- [Example: contracts](../../dotnet-backend/references/example-application-api.md)
