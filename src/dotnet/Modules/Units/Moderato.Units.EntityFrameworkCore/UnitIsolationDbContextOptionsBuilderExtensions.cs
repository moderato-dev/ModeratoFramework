using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Units.EntityFrameworkCore;

/// <summary>Turns on unit isolation for a module's DbContext.</summary>
public static class UnitIsolationDbContextOptionsBuilderExtensions
{
    /// <summary>Turns on unit isolation for the rows marked <see cref="UnitOwnership.IsOwnedBy{TUnit}"/>: the query
    /// filter, the guard on every save, and the refusal of <c>IgnoreQueryFilters()</c> past it. The DbContext
    /// implements <see cref="IUnitIsolatedDbContext"/>.</summary>
    /// <param name="optionsBuilder">The DbContext options.</param>
    public static DbContextOptionsBuilder UseUnitIsolation(this DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);

        if (optionsBuilder.Options.FindExtension<UnitIsolationOptionsExtension>() is null)
        {
            ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(
                new UnitIsolationOptionsExtension());
            optionsBuilder.AddInterceptors(
                UnitWriteGuard.Instance,
                ArchivedUnitGuard.Instance,
                IgnoreUnitFilterGuard.Instance,
                UnitTreeEvictor.Instance);
        }

        return optionsBuilder;
    }

    /// <inheritdoc cref="UseUnitIsolation(DbContextOptionsBuilder)"/>
    /// <typeparam name="TContext">The DbContext type.</typeparam>
    public static DbContextOptionsBuilder<TContext> UseUnitIsolation<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder)
        where TContext : DbContext =>
        (DbContextOptionsBuilder<TContext>)UseUnitIsolation((DbContextOptionsBuilder)optionsBuilder);

    private sealed class UnitIsolationOptionsExtension : IDbContextOptionsExtension
    {
        public DbContextOptionsExtensionInfo Info => field ??= new ExtensionInfo(this);

        public void ApplyServices(IServiceCollection services) =>
            new EntityFrameworkServicesBuilder(services).TryAdd<IConventionSetPlugin, UnitFilterConventionPlugin>();

        public void Validate(IDbContextOptions options)
        {
        }

        private sealed class ExtensionInfo(
            IDbContextOptionsExtension extension
        ) : DbContextOptionsExtensionInfo(extension)
        {
            public override bool IsDatabaseProvider => false;

            public override string LogFragment => "using Moderato unit isolation ";

            public override int GetServiceProviderHashCode() => 0;

            public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) =>
                other is ExtensionInfo;

            public override void PopulateDebugInfo(IDictionary<string, string> debugInfo) =>
                debugInfo["Moderato:UnitIsolation"] = "1";
        }
    }
}
