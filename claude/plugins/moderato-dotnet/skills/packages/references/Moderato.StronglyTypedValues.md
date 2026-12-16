# Moderato.StronglyTypedValues

Contracts for strongly typed values (IDs): `[StronglyTypedId]`, `IStronglyTypedValue<TSelf, TValue>`, `IId<TSelf, TValue>`, the per-assembly catalog and its visitor, and the reflection-free System.Text.Json converter base the generated `[JsonConverter]` derives from. BCL only. The generator is [Moderato.StronglyTypedValues.Generators](Moderato.StronglyTypedValues.Generators.md).

## Install
1. `<PackageReference Include="Moderato.StronglyTypedValues" />` (or via `Moderato.Layer.Domain` / `.Contracts`)
2. Module `Install`: `services.AddStronglyTypedValues(BankingStronglyTypedValues.Catalog)` (singleton `IStronglyTypedValueCatalog` per catalog, each added once; `params`). Layers read `IEnumerable<IStronglyTypedValueCatalog>`: EF Core via [Moderato.EntityFrameworkCore.StronglyTypedValues](Moderato.EntityFrameworkCore.StronglyTypedValues.md), OpenAPI schemas. JSON needs no registration: every type carries a generated `[JsonConverter]`.

## Types
|Type|Use|
|-|-|
|`StronglyTypedIdAttribute`|`[StronglyTypedId]` marks a `readonly partial record struct` with one positional `Value` as an ID; `[StronglyTypedId(GuidKind)]` for a `Guid` ID; `Owner = "reservations"` for an ID another module or system assigns (no `New`, no `GuidKind`, ADR-0043)|
|`IStronglyTypedValue<TSelf, TValue>`|`TValue Value`, `static abstract TSelf From(TValue)` (trusted, no validation); extends `IEquatable<TSelf>`, `ISpanParsable<TSelf>` (so `IParsable<TSelf>`)|
|`IId<TSelf, TValue>`|`IStronglyTypedValue` of an ID (no validation)|
|`GuidKind`|`V4`, `V7`, `SqlServerSequential`: `[StronglyTypedId(GuidKind.…)]` on a `Guid` ID, required (no default); picks the generated `New`|
|`SqlServerSequentialGuid`|`Create(DateTimeOffset)`: a Guid SQL Server sorts in creation order (timestamp in the last 6 bytes, which SQL Server compares first); per millisecond, random within one|
|`IStronglyTypedValueCatalog`|`Accept(IStronglyTypedValueVisitor)`: calls the visitor once per strongly typed value of an assembly, ordered by full type name|
|`IStronglyTypedValueVisitor`|`VisitId<TId, TValue>(string? owner) where TId : struct, IId<TId, TValue> where TValue : notnull`|
|`Json.StronglyTypedValueJsonConverter<TSelf, TValue>`|Abstract `JsonConverter<TSelf>`: raw value; also dictionary keys; trimming/AOT safe. The generator derives `<Type>JsonConverter` per type and names it in `[JsonConverter]`; `protected virtual Wrap(TValue)` (`From` for IDs)|
|`StronglyTypedValueServiceCollectionExtensions.AddStronglyTypedValues`|`IServiceCollection.AddStronglyTypedValues(params IStronglyTypedValueCatalog[])`: `TryAddEnumerable` singleton `IStronglyTypedValueCatalog` per catalog|

`TValue`: `int`, `long`, `Guid`, `string` (what the generator supports). An ID has no validation: `From`, parsing and JSON accept every value of `TValue`; a value with rules is a value object (ADR-0023).

## Use
```csharp
// Banking.Domain.Shared: the generator adds IId, IParsable and BankingStronglyTypedValues.Catalog
[StronglyTypedId]
public readonly partial record struct CustomerId(long Value);

// Generic code per ID, no reflection: a layer package writes one visitor
public sealed class SchemaVisitor : IStronglyTypedValueVisitor
{
    public Dictionary<Type, string> Formats { get; } = [];

    public void VisitId<TId, TValue>(string? owner)
        where TId : struct, IId<TId, TValue>
        where TValue : notnull =>
        Formats[typeof(TId)] = typeof(TValue) == typeof(long) ? "int64" : "other";
}

var visitor = new SchemaVisitor();
BankingStronglyTypedValues.Catalog.Accept(visitor);

// JSON: numbers stay numbers, Guid/string IDs are strings; the generated [JsonConverter] needs no registration
JsonSerializer.Serialize(new CustomerId(42));   // 42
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
|`JsonSerializerContext` in the same assembly as the type|Does not see the generated `[JsonConverter]` (source generators do not see each other's output): declare contexts in another assembly (Api, Host, a client)|

## Rules
- [Domain modelling: IDs](../../dotnet-backend/references/domain-modelling.md)
- [Example: domain](../../dotnet-backend/references/example-domain.md)
- ADR-0012 (package structure: catalog and visitor) · ADR-0023 (typed IDs)
- ADR-0043 (IDs owned elsewhere: `Owner`)
- ADR-0042 (package rename, one catalog, generated `[JsonConverter]`)
- Breaking renames (`Moderato.Ids` → `Moderato.StronglyTypedValues`, catalog, `[Id]`, `AddIds`, `UseIds`, Guid kinds): [upgrade guide 0.1.0](../../../../moderato-engineering/skills/upgrade/versions/0.1.0.md)
