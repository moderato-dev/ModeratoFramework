using System.Linq.Expressions;
using Moderato.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.StronglyTypedValues.Tests;

/// <summary>
/// The generated catalog hands every ID to a visitor as type arguments. These visitors are the shapes the API (OpenAPI)
/// and database (EF Core value converters) packages build on; JSON is in <see cref="SerializingIdsAsJson"/>.
/// The catalog of this assembly (<c>Moderato.StronglyTypedValues.Tests</c>, no layer segment) is <c>TestsStronglyTypedValues</c>.
/// </summary>
public sealed class VisitingTheCatalog
{
    [Fact]
    public void Visits_every_id_of_the_assembly_once_ordered_by_full_name()
    {
        var visitor = new RecordingVisitor();

        TestsStronglyTypedValues.Catalog.Accept(visitor);

        Assert.Equal(
            [
                (typeof(AccountId), typeof(Guid)),
                (typeof(BranchId), typeof(int)),
                (typeof(CustomerId), typeof(long)),
                (typeof(LedgerEntryId), typeof(Guid)),
                (typeof(SessionId), typeof(Guid)),
                (typeof(TenantId), typeof(string)),
            ],
            visitor.Visited);
    }

    [Fact]
    public void Rejects_a_missing_visitor() => Assert.Throws<ArgumentNullException>(() => TestsStronglyTypedValues.Catalog.Accept(null!));

    [Fact]
    public void An_OpenAPI_visitor_maps_each_id_to_the_schema_of_its_value()
    {
        var visitor = new SchemaVisitor();

        TestsStronglyTypedValues.Catalog.Accept(visitor);

        Assert.Equal(("integer", "int64"), visitor.Schemas[typeof(CustomerId)]);
        Assert.Equal(("integer", "int32"), visitor.Schemas[typeof(BranchId)]);
        Assert.Equal(("string", "uuid"), visitor.Schemas[typeof(AccountId)]);
        Assert.Equal(("string", null), visitor.Schemas[typeof(TenantId)]);
    }

    [Fact]
    public void An_EF_Core_visitor_builds_value_converter_expressions_per_id()
    {
        var visitor = new ValueConverterVisitor();

        TestsStronglyTypedValues.Catalog.Accept(visitor);

        var (toProvider, fromProvider) = visitor.Converters[typeof(CustomerId)];
        Assert.Equal(42L, toProvider.Compile().DynamicInvoke(new CustomerId(42)));
        Assert.Equal(new CustomerId(42), fromProvider.Compile().DynamicInvoke(42L));
        Assert.Equal(6, visitor.Converters.Count);
    }

    private sealed class RecordingVisitor : IStronglyTypedValueVisitor
    {
        public List<(Type Id, Type Value)> Visited { get; } = [];

        public void VisitId<TId, TValue>(string? owner)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull =>
            Visited.Add((typeof(TId), typeof(TValue)));
    }

    /// <summary>What <c>Moderato.AspNetCore.OpenApi</c> needs: the ID type and the JSON schema of its value.</summary>
    private sealed class SchemaVisitor : IStronglyTypedValueVisitor
    {
        public Dictionary<Type, (string Type, string? Format)> Schemas { get; } = [];

        public void VisitId<TId, TValue>(string? owner)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull =>
            Schemas[typeof(TId)] = typeof(TValue) switch
            {
                var t when t == typeof(long) => ("integer", "int64"),
                var t when t == typeof(int) => ("integer", "int32"),
                var t when t == typeof(Guid) => ("string", "uuid"),
                _ => ("string", null),
            };
    }

    /// <summary>
    /// What <c>Moderato.EntityFrameworkCore.StronglyTypedValues</c> needs: <c>ValueConverter&lt;TId, TValue&gt;</c> takes expressions.
    /// An expression tree cannot call a static abstract member (CS8927), so <c>TId.From</c> goes through a generic helper.
    /// </summary>
    private sealed class ValueConverterVisitor : IStronglyTypedValueVisitor
    {
        public Dictionary<Type, (LambdaExpression ToProvider, LambdaExpression FromProvider)> Converters { get; } = [];

        public void VisitId<TId, TValue>(string? owner)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull
        {
            Expression<Func<TId, TValue>> toProvider = id => id.Value;
            Expression<Func<TValue, TId>> fromProvider = value => Create<TId, TValue>(value);
            Converters[typeof(TId)] = (toProvider, fromProvider);
        }

        private static TId Create<TId, TValue>(TValue value)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull =>
            TId.From(value);
    }
}
