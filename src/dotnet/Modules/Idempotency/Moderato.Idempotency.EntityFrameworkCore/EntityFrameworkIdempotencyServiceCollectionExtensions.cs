using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.EntityFrameworkCore;
using Moderato.Idempotency.Abstractions;
using Moderato.Modularity;

namespace Moderato.Idempotency.EntityFrameworkCore;

/// <summary>Registers a module's durable idempotency store over its own DbContext.</summary>
public static class EntityFrameworkIdempotencyServiceCollectionExtensions
{
    private const int CleanupBatchSize = 1000;

    /// <summary>Gives <paramref name="module"/> its EF Core <see cref="IIdempotencyStore"/>: the record commits in the
    /// transaction of the handler's changes. Map the table with
    /// <see cref="IdempotencyModelBuilderExtensions.ApplyModeratoIdempotency"/> and use no retrying execution
    /// strategy. Expired records are deleted.</summary>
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
        services.AddModuleTableCleanup<TDbContext>((db, _, now, cancellationToken) =>
            db.DeleteExpiredIdempotencyRecordsAsync(now, CleanupBatchSize, cancellationToken));
        return services;
    }
}
