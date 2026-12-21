using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Domain.Performances;

/// <summary>A performance's title: trimmed, not empty, at most <see cref="StringLengths.Name"/> characters.</summary>
public sealed record PerformanceTitle
{
    private PerformanceTitle(string value) => Value = value;

    /// <summary>The title.</summary>
    public string Value { get; }

    /// <summary>Checks raw input at the edge.</summary>
    /// <param name="value">The raw title.</param>
    /// <returns>The title, or why it is not valid.</returns>
    public static Result<PerformanceTitle, PerformanceErrors.InvalidTitle> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new PerformanceErrors.InvalidTitle(PerformanceTitleProblem.Empty);

        if (trimmed.Length > StringLengths.Name)
            return new PerformanceErrors.InvalidTitle(PerformanceTitleProblem.TooLong);

        return new PerformanceTitle(trimmed);
    }

    /// <summary>Rebuilds a stored title without checks.</summary>
    /// <param name="value">The stored title.</param>
    /// <returns>The title.</returns>
    public static PerformanceTitle FromStorage(string value) => new(value);
}
