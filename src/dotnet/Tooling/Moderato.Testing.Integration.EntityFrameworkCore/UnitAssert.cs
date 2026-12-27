using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units;
using Moderato.Units.EntityFrameworkCore;
using Xunit;

namespace Moderato.Testing.Integration.EntityFrameworkCore;

/// <summary>The unit level of every entity (ADR-0065).</summary>
public static class UnitAssert
{
    /// <summary>Fails when an entity of <typeparamref name="TDbContext"/> does not say where it belongs:
    /// <c>IsOwnedBy&lt;TUnit&gt;()</c>, <c>IsSharedAcrossUnits()</c> or <c>IsUnit()</c>. An app without units
    /// (no <c>AddModeratoUnits()</c>) passes. Reads the model only: no database needed.</summary>
    /// <typeparam name="TDbContext">The module's DbContext.</typeparam>
    /// <param name="services">The services of the host.</param>
    public static void EveryEntityDeclaresItsUnit<TDbContext>(IServiceProvider services)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        using var scope = services.CreateScope();
        if (scope.ServiceProvider.GetService<IUnitContext>() is null)
            return;

        var undeclared = scope.ServiceProvider.GetRequiredService<TDbContext>().Model.GetEntityTypes()
            .Where(entityType => !entityType.IsOwned() && !IsOfTheFramework(entityType) && !entityType.DeclaresUnit())
            .Select(entityType => entityType.DisplayName())
            .Order(StringComparer.Ordinal)
            .ToList();
        if (undeclared.Count > 0)
        {
            Assert.Fail($"Entities of {typeof(TDbContext).Name} without a unit level (IsOwnedBy<TUnit>(), or "
                + "IsSharedAcrossUnits() when every unit may see them):"
                + $"{Environment.NewLine}- {string.Join($"{Environment.NewLine}- ", undeclared)}");
        }
    }

    // Outbox, inbox and idempotency rows: the framework isolates them itself.
    private static bool IsOfTheFramework(IReadOnlyEntityType entityType) =>
        entityType.ClrType.Assembly.GetName().Name is { } name
        && (name.StartsWith("Moderato.EntityFrameworkCore.", StringComparison.Ordinal)
            || (name.StartsWith("Moderato.", StringComparison.Ordinal)
                && name.EndsWith(".EntityFrameworkCore", StringComparison.Ordinal)));
}
