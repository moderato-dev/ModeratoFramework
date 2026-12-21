using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Context;
using Moderato.Messaging.Abstractions;
using Moderato.Modularity;

namespace Moderato.Messaging;

/// <summary>
/// Explicit messaging registration: per module (<see cref="AddMessaging"/>) and per host
/// (<see cref="AddModeratoMessaging"/>).
/// </summary>
public static class MessagingServiceCollectionExtensions
{
    /// <summary>
    /// Registers what <paramref name="module"/> publishes, consumes and translates, and its keyed scoped
    /// <see cref="IOutbox"/>. Call once per module, in <c>IModule.Install</c>. Rules that span modules are checked when
    /// the registry is first used (on start).
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="module">The module name (<c>IModule.Name</c>, camelCase).</param>
    /// <param name="configure">Registers publications, subscriptions, domain event handlers and stores.</param>
    /// <returns>The same services.</returns>
    /// <exception cref="ArgumentException">The module name is not camelCase.</exception>
    /// <exception cref="InvalidOperationException">The module is registered twice, or <c>On&lt;T&gt;()</c> has no
    /// <c>HandleWith</c>.</exception>
    public static IServiceCollection AddMessaging(
        this IServiceCollection services,
        string module,
        Action<ModuleMessagingBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        if (!ModuleName.IsValid(module))
        {
            throw new ArgumentException($"'{module}' is not a module name ({ModuleName.Pattern}).", nameof(module));
        }

        if (services.Any(
            d => d.ImplementationInstance is ModuleMessagingRegistration existing && existing.Module == module))
        {
            throw new InvalidOperationException($"Messaging of module '{module}' is registered twice.");
        }

        AddCore(services);
        var registration = new ModuleMessagingRegistration(module);
        configure(new ModuleMessagingBuilder(services, registration));
        registration.ThrowIfSubscriptionUnfinished();
        registration.Seal();
        services.AddSingleton(registration);
        services.AddKeyedScoped<IOutbox>(module, (provider, _) => new Outbox(
            module,
            provider.GetRequiredService<MessagingRegistry>(),
            provider.GetRequiredService<MessageSerializer>(),
            provider.GetRequiredKeyedService<IOutboxStore>(module),
            provider.GetRequiredService<IContextPropagator>(),
            provider.GetRequiredService<TimeProvider>()));
        return services;
    }

    /// <summary>
    /// Adds the messaging runtime of the host: <see cref="IMessagePump"/>, <see cref="OutboxRelay"/> and its background
    /// service, options validated on start, metrics and tracing. Configure exactly one transport in
    /// <paramref name="configure"/>.
    /// </summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configure">Sets the transport and options.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddModeratoMessaging(
        this IServiceCollection services,
        Action<ModeratoMessagingBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        AddCore(services);
        services.AddOptions<OutboxRelayOptions>().ValidateOnStart();
        services.AddOptions<MessagePumpOptions>().ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<OutboxRelayOptions>>(new OutboxRelayOptionsValidator()));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<MessagePumpOptions>>(new MessagePumpOptionsValidator()));

        services.TryAddSingleton(
            provider => new MessagingMetrics(
                provider.GetService<IMeterFactory>(),
                provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton(provider => new MessagePump(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<MessagingRegistry>(),
            provider.GetRequiredService<MessageSerializer>(),
            provider.GetRequiredService<IOptions<MessagePumpOptions>>(),
            provider.GetRequiredService<MessagingMetrics>(),
            Logger<MessagePump>(provider)));
        services.TryAddSingleton<IMessagePump>(provider => provider.GetRequiredService<MessagePump>());
        services.TryAddSingleton(provider => new OutboxRelay(
            provider,
            provider.GetRequiredService<MessagingRegistry>(),
            provider.GetRequiredService<IOptionsMonitor<OutboxRelayOptions>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<MessagingMetrics>(),
            Logger<OutboxRelay>(provider)));
        services.TryAddSingleton(
            provider => new MessagingStartupValidator(provider, provider.GetRequiredService<MessagingRegistry>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, OutboxRelayService>(
            provider => new OutboxRelayService(
                provider.GetRequiredService<OutboxRelay>(),
                provider.GetRequiredService<OutboxSignal>(),
                provider.GetRequiredService<MessagingStartupValidator>(),
                provider.GetRequiredService<IOptions<OutboxRelayOptions>>(),
                provider.GetRequiredService<TimeProvider>(),
                Logger<OutboxRelayService>(provider))));

        new ModeratoMessagingBuilder(services).Configure(configure);
        return services;
    }

    /// <summary>
    /// Replaces the transport the host chose with another, after the host registered its services: for a test fixture
    /// that runs the production transport (<c>ConfigureTestServices</c>) while the host uses the in-process one in
    /// <c>Testing</c>. The subscriptions and the relay and pump settings of the host stay.
    /// </summary>
    /// <param name="services">The host's services, with <see cref="AddModeratoMessaging"/> already called.</param>
    /// <param name="configure">Sets the new transport (<c>UseAzureServiceBus(…)</c>, <c>UseInProcess()</c>).</param>
    /// <returns>The same services.</returns>
    /// <exception cref="InvalidOperationException">The host has no messaging runtime yet.</exception>
    public static IServiceCollection ReplaceModeratoMessagingTransport(
        this IServiceCollection services,
        Action<ModeratoMessagingBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        var transport = services.SingleOrDefault(d => d.ServiceType == typeof(MessagingTransportRegistration))
            ?? throw new InvalidOperationException(
                "No message transport to replace: the host calls AddModeratoMessaging first.");
        foreach (var descriptor in ((MessagingTransportRegistration)transport.ImplementationInstance!).Descriptors)
            services.Remove(descriptor);
        services.Remove(transport);
        new ModeratoMessagingBuilder(services).Configure(configure);
        return services;
    }

    private static void AddCore(IServiceCollection services)
    {
        services.AddModeratoContext();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(
            provider => new MessagingRegistry(provider.GetServices<ModuleMessagingRegistration>()));
        services.TryAddSingleton<IMessagingRegistry>(provider => provider.GetRequiredService<MessagingRegistry>());
        services.TryAddSingleton(_ => new MessageSerializer());
        services.TryAddSingleton(_ => new OutboxSignal());
        services.TryAddSingleton<IOutboxSignal>(provider => provider.GetRequiredService<OutboxSignal>());
        services.TryAddScoped<IDomainEventDispatcher>(
            provider => new DomainEventDispatcher(provider.GetRequiredService<MessagingRegistry>(), provider));
    }

    private static ILogger<T> Logger<T>(IServiceProvider provider) =>
        provider.GetService<ILogger<T>>() ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<T>.Instance;
}
