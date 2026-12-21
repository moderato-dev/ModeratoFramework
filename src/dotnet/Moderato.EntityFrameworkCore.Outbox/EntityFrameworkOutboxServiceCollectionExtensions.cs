using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Modularity;

namespace Moderato.EntityFrameworkCore.Outbox;

/// <summary>Registers a module's durable outbox and inbox over its own DbContext.</summary>
public static class EntityFrameworkOutboxServiceCollectionExtensions
{
    /// <summary>
    /// Gives <paramref name="module"/> its EF Core <see cref="IOutboxStore"/> and <see cref="IInboxStore"/> (keyed by
    /// module name, scoped: over the scope's <typeparamref name="TDbContext"/>), so the module's <see cref="IOutbox"/>
    /// writes into the caller's unit of work, and nudges the relay after a commit that appended. The DbContext maps the
    /// tables with <see cref="OutboxModelBuilderExtensions.ApplyModeratoOutbox"/> and is registered with
    /// <c>AddDbContext</c>.
    /// </summary>
    /// <typeparam name="TDbContext">The module's DbContext.</typeparam>
    /// <param name="services">The host's services.</param>
    /// <param name="module">The module name (<c>IModule.Name</c>, camelCase).</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentException">The module name is not camelCase.</exception>
    /// <exception cref="InvalidOperationException">The module already has an outbox store.</exception>
    public static IServiceCollection AddEntityFrameworkOutbox<TDbContext>(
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
            d => d.ServiceType == typeof(IOutboxStore) && d.IsKeyedService && Equals(d.ServiceKey, module)))
        {
            throw new InvalidOperationException($"Module '{module}' already has an outbox store: register it once.");
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddKeyedScoped<IOutboxStore>(module, (provider, _) =>
            new EntityFrameworkOutboxStore(
                provider.GetRequiredService<TDbContext>(),
                provider.GetRequiredService<TimeProvider>()));
        services.AddKeyedScoped<IInboxStore>(module, (provider, _) =>
            new EntityFrameworkInboxStore(
                provider.GetRequiredService<TDbContext>(),
                provider.GetRequiredService<TimeProvider>()));
        services.ConfigureDbContext<TDbContext>((provider, options) =>
            options.AddInterceptors(new OutboxSaveChangesInterceptor(provider.GetRequiredService<IOutboxSignal>())));
        return services;
    }

    /// <summary>
    /// Gives the module its EF Core outbox and inbox from its messaging registration:
    /// <c>services.AddMessaging("banking", m =>
    /// m.Publishes&lt;...&gt;(...).UseEntityFrameworkOutbox&lt;BankingDbContext&gt;())</c>. Same as
    /// <see cref="AddEntityFrameworkOutbox{TDbContext}"/> with the builder's module name.
    /// </summary>
    /// <typeparam name="TDbContext">The module's DbContext.</typeparam>
    /// <param name="builder">The module's messaging builder.</param>
    /// <returns>The same builder.</returns>
    public static ModuleMessagingBuilder UseEntityFrameworkOutbox<TDbContext>(this ModuleMessagingBuilder builder)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddEntityFrameworkOutbox<TDbContext>(builder.Module);
        return builder;
    }
}
