using Microsoft.AspNetCore.Builder;
using Moderato.Units.Primitives;

namespace Moderato.Units.AspNetCore;

/// <summary>Per-endpoint unit settings.</summary>
public static class UnitEndpointConventionBuilderExtensions
{
    /// <summary>These endpoints work on the data of a <typeparamref name="TUnit"/>: a request outside one gets 404
    /// <see cref="UnitProblemCodes.UnitRequired"/> instead of an error at the first query.</summary>
    /// <typeparam name="TUnit">The unit type.</typeparam>
    /// <param name="builder">An endpoint or a group.</param>
    public static IEndpointConventionBuilder RequireUnit<TUnit>(this IEndpointConventionBuilder builder)
        where TUnit : Unit
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.WithMetadata(new RequiredUnitMetadata(typeof(TUnit)));
    }
}

internal sealed record RequiredUnitMetadata(Type UnitType);
