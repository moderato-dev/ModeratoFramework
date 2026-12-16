using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Moderato.Ids;

namespace Moderato.EntityFrameworkCore.Ids;

/// <summary>
/// Stores a strongly typed ID as its underlying value: <c>id.Value</c> to the column, <c>TId.From(value)</c> back.
/// Registered for every ID of the catalogs by <see cref="IdModelConfigurationBuilderExtensions.UseStronglyTypedIds"/>.
/// </summary>
/// <typeparam name="TId">The ID type.</typeparam>
/// <typeparam name="TValue">Its underlying value type.</typeparam>
public sealed class IdValueConverter<TId, TValue> : ValueConverter<TId, TValue>
    where TId : struct, IId<TId, TValue>
    where TValue : notnull
{
    // An expression tree cannot call a static abstract member (CS8927): TId.From goes through a generic method.
    private static readonly Expression<Func<TId, TValue>> ToProvider = id => id.Value;
    private static readonly Expression<Func<TValue, TId>> FromProvider = value => Create(value);

    /// <summary>Creates the converter.</summary>
    public IdValueConverter()
        : base(ToProvider, FromProvider)
    {
    }

    private static TId Create(TValue value) => TId.From(value);
}
