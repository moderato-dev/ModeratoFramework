using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modularity;

namespace Moderato.EntityFrameworkCore;

/// <summary>Registers a module's DbContext on SQL Server.</summary>
public static class ModuleDbContextServiceCollectionExtensions
{
    private const string DefaultConnectionStringName = "Default";

    /// <summary>Registers <typeparamref name="TDbContext"/> on the connection string named after the module, else
    /// <c>Default</c> (names ignore case). It is read when the first DbContext is built: build-time OpenAPI generation
    /// runs the app without one.</summary>
    /// <exception cref="ArgumentException">The module name is not camelCase.</exception>
    public static IServiceCollection AddModuleDbContext<TDbContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string module,
        Action<DbContextOptionsBuilder>? options = null)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        if (!ModuleName.IsValid(module))
            throw new ArgumentException($"'{module}' is not a module name ({ModuleName.Pattern}).", nameof(module));

        return services.AddDbContext<TDbContext>(builder =>
        {
            builder.UseSqlServer(ConnectionString(configuration, module));
            options?.Invoke(builder);
        });
    }

    private static string ConnectionString(IConfiguration configuration, string module) =>
        configuration.GetConnectionString(module)
        ?? configuration.GetConnectionString(DefaultConnectionStringName)
        ?? throw new InvalidOperationException(
            $"Connection string '{module}' (or '{DefaultConnectionStringName}') is missing.");
}
