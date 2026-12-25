using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications;

/// <summary>Registers notifications (ADR-0071).</summary>
public static class NotificationServiceCollectionExtensions
{
    /// <summary>Adds routing, dispatching, links and summary mails. The app adds the channels, the user lookup and
    /// the stores.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configure">Sets the options in code.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoNotifications(
        this IServiceCollection services, Action<NotificationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.AddOptions<NotificationOptions>();
        if (configure is not null)
            options.Configure(configure);

        services.TryAddSingleton(provider => new NotificationTypes(provider.GetServices<NotificationTypeDefinition>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NotificationTypesCheck>());
        services.TryAddSingleton<INotificationPolicy, NoNotificationLimits>();
        services.TryAddSingleton<INotificationTranslator, KeyNotificationTranslator>();
        services.TryAddScoped<NotificationRouter>();
        services.TryAddScoped<NotificationDispatcher>();
        services.TryAddScoped<NotificationLinks>();
        services.TryAddScoped<NotificationDigestRunner>();
        return services;
    }

    /// <summary>Registers a notification type. Each module registers its own; a wrong one fails at start.</summary>
    /// <typeparam name="TType">The notification type.</typeparam>
    /// <param name="services">The host's services.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddNotificationType<TType>(this IServiceCollection services)
        where TType : class, INotificationType<TType>
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(NotificationTypeDefinition.Of<TType>());
        return services;
    }
}

internal sealed class NoNotificationLimits : INotificationPolicy
{
    public Task<NotificationTypePolicy> GetAsync(string typeKey, Guid? tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(NotificationTypePolicy.None);
}

// Fallback until the app connects its localization: the key with the parameters filled in.
internal sealed class KeyNotificationTranslator : INotificationTranslator
{
    public string Translate(NotificationText text, string language) =>
        text.Parameters.Count == 0
            ? text.Key
            : string.Create(CultureInfo.InvariantCulture, $"{text.Key} ({Pairs(text)})");

    private static string Pairs(NotificationText text) =>
        string.Join(", ", text.Parameters.Select(p => $"{p.Key}={p.Value}"));
}

// Builds NotificationTypes at start, so a wrong or duplicate type fails the host and not the first dispatch.
internal sealed class NotificationTypesCheck(
    IServiceProvider services
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = services.GetRequiredService<NotificationTypes>();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
