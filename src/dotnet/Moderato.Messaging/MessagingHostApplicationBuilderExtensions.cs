using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Messaging;

/// <summary>Adds messaging to a host, with options from configuration.</summary>
public static class MessagingHostApplicationBuilderExtensions
{
    /// <summary>
    /// <see cref="MessagingServiceCollectionExtensions.AddModeratoMessaging"/> with <see cref="OutboxRelayOptions"/>
    /// and <see cref="MessagePumpOptions"/> bound from their sections first; <paramref name="configure"/> may change
    /// them after.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Sets the transport (<c>m.UseInProcess()</c>) and options.</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoMessaging(
        this IHostApplicationBuilder builder,
        Action<ModeratoMessagingBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var relay = builder.Configuration.GetSection(OutboxRelayOptions.SectionName);
        var pump = builder.Configuration.GetSection(MessagePumpOptions.SectionName);
        builder.Services.AddOptions<OutboxRelayOptions>().Configure(options => Bind(relay, options));
        builder.Services.AddOptions<MessagePumpOptions>().Configure(
            options => Read(
                pump,
                nameof(options.MaxHandlerAttempts),
                int.Parse,
                value => options.MaxHandlerAttempts = value));
        builder.Services.AddModeratoMessaging(configure);
        return builder;
    }

    // Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
    private static void Bind(IConfigurationSection section, OutboxRelayOptions options)
    {
        Read(section, nameof(options.IsEnabled), (text, _) => bool.Parse(text), value => options.IsEnabled = value);
        Read(section, nameof(options.BatchSize), int.Parse, value => options.BatchSize = value);
        Read(section, nameof(options.PollingInterval), TimeSpan.Parse, value => options.PollingInterval = value);
        Read(section, nameof(options.LeaseDuration), TimeSpan.Parse, value => options.LeaseDuration = value);
        Read(section, nameof(options.RetryBaseDelay), TimeSpan.Parse, value => options.RetryBaseDelay = value);
        Read(section, nameof(options.RetryBackoffFactor), double.Parse, value => options.RetryBackoffFactor = value);
        Read(section, nameof(options.RetryMaxDelay), TimeSpan.Parse, value => options.RetryMaxDelay = value);
        Read(section, nameof(options.RetryJitterRatio), double.Parse, value => options.RetryJitterRatio = value);
        Read(section, nameof(options.MaxAttempts), int.Parse, value => options.MaxAttempts = value);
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
