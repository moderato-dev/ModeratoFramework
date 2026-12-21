using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.EntityFrameworkCore.MultiTenancy;

/// <summary>Turns on tenant isolation for a module's DbContext.</summary>
public static class TenantIsolationDbContextOptionsBuilderExtensions
{
    /// <summary>
    /// Turns on tenant isolation for the rows marked <see cref="TenantOwnership.IsTenantOwned"/>: the tenant query
    /// filter, the save guard that stamps and checks the tenant, and the refusal of <c>IgnoreQueryFilters()</c> past
    /// the tenant filter. The DbContext implements <see cref="ITenantIsolatedDbContext"/>. Call it in the module's
    /// <c>AddXDatabase</c>.
    /// </summary>
    /// <param name="optionsBuilder">The DbContext options.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static DbContextOptionsBuilder UseTenantIsolation(this DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);

        if (optionsBuilder.Options.FindExtension<TenantIsolationOptionsExtension>() is null)
        {
            ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(
                new TenantIsolationOptionsExtension());
            optionsBuilder.AddInterceptors(TenantWriteGuard.Instance, IgnoreQueryFiltersGuard.Instance);
        }

        return optionsBuilder;
    }

    /// <inheritdoc cref="UseTenantIsolation(DbContextOptionsBuilder)"/>
    /// <typeparam name="TContext">The DbContext type.</typeparam>
    public static DbContextOptionsBuilder<TContext> UseTenantIsolation<TContext>(
        this DbContextOptionsBuilder<TContext> optionsBuilder)
        where TContext : DbContext =>
        (DbContextOptionsBuilder<TContext>)UseTenantIsolation((DbContextOptionsBuilder)optionsBuilder);

    private sealed class TenantIsolationOptionsExtension : IDbContextOptionsExtension
    {
        public DbContextOptionsExtensionInfo Info => field ??= new ExtensionInfo(this);

        public void ApplyServices(IServiceCollection services) =>
            new EntityFrameworkServicesBuilder(services).TryAdd<IConventionSetPlugin, TenantFilterConventionPlugin>();

        public void Validate(IDbContextOptions options)
        {
        }

        private sealed class ExtensionInfo(
            IDbContextOptionsExtension extension
        ) : DbContextOptionsExtensionInfo(extension)
        {
            public override bool IsDatabaseProvider => false;

            public override string LogFragment => "using Moderato tenant isolation ";

            public override int GetServiceProviderHashCode() => 0;

            public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) =>
                other is ExtensionInfo;

            public override void PopulateDebugInfo(IDictionary<string, string> debugInfo) =>
                debugInfo["Moderato:TenantIsolation"] = "1";
        }
    }
}
