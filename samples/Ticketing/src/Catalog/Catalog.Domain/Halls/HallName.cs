using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Domain.Halls;

/// <summary>A hall's name: trimmed, not empty, at most <see cref="StringLengths.Name"/> characters.</summary>
public sealed record HallName
{
    private HallName(string value) => Value = value;

    /// <summary>The name.</summary>
    public string Value { get; }

    /// <summary>Checks raw input at the edge.</summary>
    /// <param name="value">The raw name.</param>
    /// <returns>The name, or why it is not valid.</returns>
    public static Result<HallName, HallErrors.InvalidName> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new HallErrors.InvalidName(HallNameProblem.Empty);

        if (trimmed.Length > StringLengths.Name)
            return new HallErrors.InvalidName(HallNameProblem.TooLong);

        return new HallName(trimmed);
    }

    /// <summary>Rebuilds a stored name without checks.</summary>
    /// <param name="value">The stored name.</param>
    /// <returns>The name.</returns>
    public static HallName FromStorage(string value) => new(value);
}
