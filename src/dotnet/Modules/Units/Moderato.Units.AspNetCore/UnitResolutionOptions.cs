using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Units.Abstractions;

namespace Moderato.Units.AspNetCore;

/// <summary>Unit resolution settings, from <see cref="UnitResolutionBuilder"/>; validated on start.</summary>
public sealed class UnitResolutionOptions
{
    /// <summary>The formats of <see cref="UnitResolutionBuilder.UsePath{TUnit}"/>; none without it.</summary>
    public IReadOnlyList<string> PathFormats => [.. Formats.Select(format => format.Text)];

    /// <summary>
    /// The permission that lists the units of a type (<see cref="UnitResolutionBuilder.ListWith{TUnit}"/>).
    /// </summary>
    /// <param name="unitType">The unit type.</param>
    /// <returns>The permission; <see langword="null"/> for a type without a list.</returns>
    public string? ListPermissionOf(Type unitType)
        => ListPermissions.TryGetValue(unitType, out var permission) ? permission : null;

    internal IList<UnitPathFormat> Formats { get; } = [];

    internal IDictionary<Type, string> ListPermissions { get; } = new Dictionary<Type, string>();
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UnitResolutionOptionsValidator(
    IServiceProviderIsService services
) : IValidateOptions<UnitResolutionOptions>
{
    public ValidateOptionsResult Validate(string? name, UnitResolutionOptions options)
    {
        if (options.Formats.Count == 0 && !services.IsService(typeof(IUnitResolver)))
        {
            return ValidateOptionsResult.Fail(
                "This app has units but does not say how a request names its unit. Choose in "
                + "AddModeratoUnits(units => units...): UsePath<Project>(\"/w/{workspace}/p/{project}\") or "
                + "UseResolver<T>().");
        }

        return services.IsService(typeof(IUnitTree))
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                "The app does not say where its units are stored: add services.AddUnitTree<TDbContext>() next to the "
                + "DbContext that maps them.");
    }
}
