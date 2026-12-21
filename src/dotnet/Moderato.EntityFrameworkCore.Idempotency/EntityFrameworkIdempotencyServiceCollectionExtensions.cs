using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Idempotency.Abstractions;
using Moderato.Modularity;

namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>Registers a module's durable idempotency store over its own DbContext.</summary>
public static class EntityFrameworkIdempotencyServiceCollectionExtensions
{
    /// <summary>
    /// Gives <paramref name="module"/> its EF Core <see cref="IIdempotencyStore"/> (keyed by module name, scoped: over
    /// the scope's <typeparamref name="TDbContext"/>), so the idempotency record commits in the same transaction as the
    /// handler's changes. The module's endpoints use it through their module route group (<c>MapModules</c>) or
    /// <c>WithIdempotencyStore(module)</c>. The DbContext maps the table with
    /// <see cref="IdempotencyModelBuilderExtensions.ApplyModeratoIdempotency"/>, is registered with <c>AddDbContext</c>
    /// and has no retrying execution strategy.
    /// </summary>
    /// <typeparam name="TDbContext">The module's DbContext.</typeparam>
    /// <param name="services">The host's services.</param>
    /// <param name="module">The module name (<c>IModule.Name</c>, camelCase).</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentException">The module name is not camelCase.</exception>
    /// <exception cref="InvalidOperationException">The module already has an idempotency store.</exception>
    public static IServiceCollection AddEntityFrameworkIdempotency<TDbContext>(
        this IServiceCollection services,
        string module)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        if (!ModuleName.IsValid(module))
        {
            throw new ArgumentException($"'{module}' is not a module name ({ModuleName.Pattern}).", nameof(module));
        }

        if (services.Any(
            d => d.ServiceType == typeof(IIdempotencyStore) && d.IsKeyedService && Equals(d.ServiceKey, module)))
        {
            throw new InvalidOperationException(
                $"Module '{module}' already has an idempotency store: register it once.");
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<EntityFrameworkIdempotencyOptions>().ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<EntityFrameworkIdempotencyOptions>>(
                new EntityFrameworkIdempotencyOptionsValidator()));
        services.AddKeyedScoped<IIdempotencyStore>(module, (provider, _) => new EntityFrameworkIdempotencyStore(
            provider.GetRequiredService<TDbContext>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IOptions<EntityFrameworkIdempotencyOptions>>().Value.LockTimeout));
        return services;
    }
}
