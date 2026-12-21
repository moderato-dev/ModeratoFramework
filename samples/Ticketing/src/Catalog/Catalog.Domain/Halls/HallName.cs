using Catalog.Domain.Shared.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Contracts;
using Moderato.Results;

namespace Catalog.Domain.Halls;

public sealed record HallName
{
    private HallName(string value) => Value = value;

    public string Value { get; }

    public static Result<HallName, HallErrors.InvalidName> Create(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new HallErrors.InvalidName(HallNameProblem.Empty);

        if (trimmed.Length > StringLengths.Name)
            return new HallErrors.InvalidName(HallNameProblem.TooLong);

        return new HallName(trimmed);
    }

    public static HallName FromStorage(string value) => new(value);
}
