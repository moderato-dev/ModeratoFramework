using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.StronglyTypedValues;

namespace Moderato.EntityFrameworkCore.StronglyTypedValues;

/// <summary>
/// Stores a strongly typed value as its underlying value: <c>x.Value</c> to the column, <c>TSelf.From(value)</c> back
/// (no validation: stored data was valid when written). Registered for every type of the catalogs by
/// <see cref="StronglyTypedValueModelConfigurationBuilderExtensions.UseStronglyTypedValues"/>.
/// </summary>
/// <typeparam name="TSelf">The strongly typed value.</typeparam>
/// <typeparam name="TValue">Its underlying value type.</typeparam>
public sealed class StronglyTypedValueConverter<TSelf, TValue> : ValueConverter<TSelf, TValue>
    where TSelf : struct, IStronglyTypedValue<TSelf, TValue>
    where TValue : notnull
{
    // An expression tree cannot call a static abstract member (CS8927): TSelf.From goes through a generic method.
    private static readonly Expression<Func<TSelf, TValue>> ToProvider = value => value.Value;
    private static readonly Expression<Func<TValue, TSelf>> FromProvider = value => Create(value);

    /// <summary>Creates the converter.</summary>
    public StronglyTypedValueConverter()
        : base(ToProvider, FromProvider)
    {
    }

    private static TSelf Create(TValue value) => TSelf.From(value);
}
