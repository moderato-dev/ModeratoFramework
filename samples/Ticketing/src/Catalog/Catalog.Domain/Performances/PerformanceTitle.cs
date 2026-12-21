using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Domain.Performances;

public sealed record PerformanceTitle
{
    private PerformanceTitle(string value) => Value = value;

    public string Value { get; }

    public static Result<PerformanceTitle, PerformanceErrors.InvalidTitle> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new PerformanceErrors.InvalidTitle(PerformanceTitleProblem.Empty);

        if (trimmed.Length > StringLengths.Name)
            return new PerformanceErrors.InvalidTitle(PerformanceTitleProblem.TooLong);

        return new PerformanceTitle(trimmed);
    }

    public static PerformanceTitle FromStorage(string value) => new(value);
}
