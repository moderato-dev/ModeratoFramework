using System.Diagnostics.Metrics;
using System.Globalization;
using Azure.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>Registers the Azure Service Bus transport.</summary>
public static class AzureServiceBusMessagingExtensions
{
    /// <summary>Sends through Azure Service Bus (a topic per publishing module) and receives per subscription of the
    /// host's modules. Options bind from <see cref="AzureServiceBusOptions.SectionName"/>; <paramref name="configure"/>
    /// changes them after.</summary>
    /// <param name="builder">The host's messaging builder.</param>
    /// <param name="configure">Changes the options after binding.</param>
    public static ModeratoMessagingBuilder UseAzureServiceBus(
        this ModeratoMessagingBuilder builder,
        Action<AzureServiceBusOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var services = builder.Services;

        services.AddOptions<AzureServiceBusOptions>().ValidateOnStart();
        services.AddSingleton<IConfigureOptions<AzureServiceBusOptions>>(
            provider => new ConfigureNamedOptions<AzureServiceBusOptions>(
                Options.DefaultName,
                options => Bind(
                    provider.GetService<IConfiguration>()?.GetSection(AzureServiceBusOptions.SectionName),
                    options)));
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<AzureServiceBusOptions>>(
                new AzureServiceBusOptionsValidator()));
        services.TryAddSingleton(provider => new ServiceBusConnection(
            provider.GetRequiredService<IOptions<AzureServiceBusOptions>>(),
            provider.GetService<IConfiguration>(),
            provider.GetService<TokenCredential>()));
        services.AddSingleton(
            provider => new MessageReceiving(
                provider.GetRequiredService<IOptions<AzureServiceBusOptions>>().Value.IsReceivingEnabled,
                IsCrossProcess: true));
        services.TryAddSingleton(provider => new ServiceBusMetrics(provider.GetService<IMeterFactory>()));
        services.TryAddSingleton(provider => ServiceBusTopology.FromRegistry(
            provider.GetRequiredService<IMessagingRegistry>(),
            provider.GetRequiredService<IOptions<AzureServiceBusOptions>>().Value.Topology));
        services.AddSingleton<IDeadLetters>(provider => new ServiceBusDeadLetters(
            provider.GetRequiredService<ServiceBusConnection>(),
            provider.GetRequiredService<ServiceBusTopology>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, ServiceBusProcessorHost>(
            provider => new ServiceBusProcessorHost(
                provider.GetRequiredService<ServiceBusConnection>(),
                provider.GetRequiredService<ServiceBusTopology>(),
                provider.GetRequiredService<IMessagePump>(),
                provider.GetRequiredService<IOptions<AzureServiceBusOptions>>(),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<ServiceBusMetrics>(),
                provider.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance)));

        return builder.UseTransport(provider => new ServiceBusTransport(
            provider.GetRequiredService<ServiceBusConnection>().Client,
            (ILogger?)provider.GetService<ILogger<ServiceBusTransport>>() ?? NullLogger.Instance));
    }

    // Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
    private static void Bind(IConfigurationSection? section, AzureServiceBusOptions options)
    {
        if (section is null)
        {
            return;
        }

        Read(
            section,
            nameof(options.ConnectionStringName),
            (text, _) => text,
            value => options.ConnectionStringName = value);
        Read(
            section,
            nameof(options.FullyQualifiedNamespace),
            (text, _) => text,
            value => options.FullyQualifiedNamespace = value);
        Read(
            section,
            nameof(options.AdministrationConnectionStringName),
            (text, _) => text,
            value => options.AdministrationConnectionStringName = value);
        Read(
            section,
            nameof(options.IsProvisioningEnabled),
            (text, _) => bool.Parse(text),
            value => options.IsProvisioningEnabled = value);
        Read(
            section,
            nameof(options.IsReceivingEnabled),
            (text, _) => bool.Parse(text),
            value => options.IsReceivingEnabled = value);
        Read(section, nameof(options.MaxConcurrentSessions), int.Parse, value => options.MaxConcurrentSessions = value);
        Read(section, nameof(options.PrefetchCount), int.Parse, value => options.PrefetchCount = value);
        Read(section, nameof(options.SessionIdleTimeout), TimeSpan.Parse, value => options.SessionIdleTimeout = value);
        Read(
            section,
            nameof(options.MaxAutoLockRenewalDuration),
            TimeSpan.Parse,
            value => options.MaxAutoLockRenewalDuration = value);
        Read(section, nameof(options.RetryBaseDelay), TimeSpan.Parse, value => options.RetryBaseDelay = value);
        Read(section, nameof(options.RetryMaxDelay), TimeSpan.Parse, value => options.RetryMaxDelay = value);

        var topology = section.GetSection(nameof(options.Topology));
        Read(
            topology,
            nameof(ServiceBusTopologySettings.MaxDeliveryCount),
            int.Parse,
            value => options.Topology.MaxDeliveryCount = value);
        Read(
            topology,
            nameof(ServiceBusTopologySettings.LockDuration),
            TimeSpan.Parse,
            value => options.Topology.LockDuration = value);
        Read(
            topology,
            nameof(ServiceBusTopologySettings.DuplicateDetectionWindow),
            TimeSpan.Parse,
            value => options.Topology.DuplicateDetectionWindow = value);
        Read(
            topology,
            nameof(ServiceBusTopologySettings.MessageTimeToLive),
            TimeSpan.Parse,
            value => options.Topology.MessageTimeToLive = value);
    }

    private static void Read<T>(
        IConfigurationSection section,
        string key,
        Func<string, IFormatProvider, T> parse,
        Action<T> set)
    {
        if (section[key] is { Length: > 0 } text)
        {
            set(parse(text, CultureInfo.InvariantCulture));
        }
    }
}
