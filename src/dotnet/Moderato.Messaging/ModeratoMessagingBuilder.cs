using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Messaging;

/// <summary>Configures the messaging runtime of a host; from <c>AddModeratoMessaging</c>.</summary>
public sealed class ModeratoMessagingBuilder
{
    private readonly List<ServiceDescriptor> _settings = [];

    internal ModeratoMessagingBuilder(IServiceCollection services) => Services = services;

    /// <summary>The host's services.</summary>
    public IServiceCollection Services { get; }

    /// <summary>
    /// Sets the one transport of the host. Called by adapters (<c>m.UseInProcess()</c>,
    /// <c>m.UseAzureServiceBus(...)</c>).
    /// </summary>
    /// <param name="factory">Creates the transport (singleton).</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">A transport is already set.</exception>
    public ModeratoMessagingBuilder UseTransport(Func<IServiceProvider, IMessageTransport> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (Services.Any(descriptor => descriptor.ServiceType == typeof(IMessageTransport)))
        {
            throw new InvalidOperationException("A message transport is already configured: a host has exactly one.");
        }

        Services.AddSingleton(factory);
        return this;
    }

    /// <summary>Changes the relay settings after configuration binding.</summary>
    /// <param name="configure">Changes the options.</param>
    /// <returns>The same builder.</returns>
    public ModeratoMessagingBuilder ConfigureRelay(Action<OutboxRelayOptions> configure)
    {
        Keep(() => Services.Configure(configure));
        return this;
    }

    /// <summary>Changes the pump settings after configuration binding.</summary>
    /// <param name="configure">Changes the options.</param>
    /// <returns>The same builder.</returns>
    public ModeratoMessagingBuilder ConfigurePump(Action<MessagePumpOptions> configure)
    {
        Keep(() => Services.Configure(configure));
        return this;
    }

    // Runs configure and records the services the transport registered (not the host's relay and pump settings).
    internal void Configure(Action<ModeratoMessagingBuilder> configure)
    {
        var before = Services.ToHashSet();
        configure(this);
        Services.AddSingleton(
            new MessagingTransportRegistration(
                [.. Services.Where(descriptor => !before.Contains(descriptor) && !_settings.Contains(descriptor))]));
    }

    private void Keep(Action register)
    {
        var before = Services.ToHashSet();
        register();
        _settings.AddRange(Services.Where(descriptor => !before.Contains(descriptor)));
    }
}
