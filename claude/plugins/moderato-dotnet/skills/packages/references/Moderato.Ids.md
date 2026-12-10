# Moderato.Ids

Contracts for strongly typed IDs: `[Id]`, `IId<TSelf, TValue>`, the per-assembly catalog and its visitor, and a reflection-free System.Text.Json converter. BCL only. The generator is [Moderato.Ids.Generators](Moderato.Ids.Generators.md).

## Install
1. `<PackageReference Include="Moderato.Ids" />` (or via `Moderato.Layer.Domain` / `.Contracts`)
2. Module `Install`: `services.AddIds(BankingIds.Catalog)` (singleton `IIdCatalog`, added once). Layers read `IEnumerable<IIdCatalog>`: EF Core via [Moderato.EntityFrameworkCore.Ids](Moderato.EntityFrameworkCore.Ids.md); JSON: `options.Converters.AddIds(catalog)`.

## Types
|Type|Use|
|-|-|
|`IdAttribute`|`[Id]` marks a `readonly partial record struct` with one positional `Value` as an ID|
|`IId<TSelf, TValue>`|`TValue Value`, `static abstract TSelf From(TValue)`; extends `IEquatable<TSelf>`, `ISpanParsable<TSelf>` (so `IParsable<TSelf>`)|
|`IIdCatalog`|`Accept(IIdVisitor)`: calls the visitor once per ID of an assembly, ordered by full type name|
|`IIdVisitor`|`Visit<TId, TValue>() where TId : struct, IId<TId, TValue> where TValue : notnull`|
|`Json.IdJsonConverter<TId, TValue>`|`JsonConverter<TId>`: raw value; also dictionary keys; trimming/AOT safe|
|`Json.IdJsonConverterCollectionExtensions.AddIds`|`IList<JsonConverter>.AddIds(IIdCatalog)`: one converter per ID|
|`IdServiceCollectionExtensions.AddIds`|`IServiceCollection.AddIds(IIdCatalog)`: `TryAddEnumerable` singleton `IIdCatalog`|

`TValue`: `int`, `long`, `Guid`, `string` (what the generator supports).

## Use
```csharp
// Banking.Domain.Shared: the generator adds IId, IParsable and BankingIds.Catalog
[Id]
public readonly partial record struct CustomerId(long Value);

// Generic code per ID, no reflection: a layer package writes one visitor
public sealed class SchemaVisitor : IIdVisitor
{
    public Dictionary<Type, string> Formats { get; } = [];

    public void Visit<TId, TValue>()
        where TId : struct, IId<TId, TValue>
        where TValue : notnull =>
        Formats[typeof(TId)] = typeof(TValue) == typeof(long) ? "int64" : "other";
}

var visitor = new SchemaVisitor();
BankingIds.Catalog.Accept(visitor);

// JSON: numbers stay numbers, Guid/string IDs are strings
var options = new JsonSerializerOptions();
options.Converters.AddIds(BankingIds.Catalog);
JsonSerializer.Serialize(new CustomerId(42), options);   // 42
```

EF Core value converters take expressions; an expression tree cannot call a static abstract member (CS8927), so call `TId.From` through a generic helper method:
```csharp
Expression<Func<TId, TValue>> toProvider = id => id.Value;
Expression<Func<TValue, TId>> fromProvider = value => Create<TId, TValue>(value);

static TId Create<TId, TValue>(TValue value)
    where TId : struct, IId<TId, TValue>
    where TValue : notnull => TId.From(value);
```

## Behaviour
|Case|Result|
|-|-|
|`long`/`int` ID in JSON|Number; a string or fraction is a `JsonException`|
|`Guid`/`string` ID in JSON|String; another token or `null` is a `JsonException`|
|`CustomerId?`|`null` ↔ `null` (System.Text.Json's nullable handling)|
|Dictionary key|`ToString()` / `TryParse`; invalid key is a `JsonException`|
|Other `TValue` (hand-written `IId`)|JSON string via `ToString()` / `TryParse`|
|`Accept(null)`|`ArgumentNullException`|

## Rules
- [Domain modelling: IDs](../../dotnet-backend/references/domain-modelling.md)
- [Example: domain](../../dotnet-backend/references/example-domain.md)
- ADR-0012 (package structure: catalog and visitor)
