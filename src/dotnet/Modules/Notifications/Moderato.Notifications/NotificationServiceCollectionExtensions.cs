using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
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
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NotificationsStartCheck>());
        services.TryAddSingleton<INotificationPolicy, NoNotificationLimits>();
        services.TryAddSingleton<INotificationTranslator, KeyNotificationTranslator>();
        services.TryAddScoped<NotificationRouter>();
        services.TryAddScoped<NotificationDispatcher>();
        // By hand: an app without links in mails or summaries registers no signer or digest store.
        services.TryAddScoped(provider => new NotificationLinks(
            provider.GetRequiredService<NotificationTypes>(),
            provider.GetRequiredService<INotificationPolicy>(),
            provider.GetRequiredService<INotificationPreferenceStore>(),
            provider.GetService<INotificationLinkSigner>()
                ?? throw new InvalidOperationException(MissingNotificationPart.LinkSigner),
            provider.GetRequiredService<IOptions<NotificationOptions>>()));
        services.TryAddScoped(provider => new NotificationDigestRunner(
            provider.GetService<INotificationDigestStore>()
                ?? throw new InvalidOperationException(MissingNotificationPart.DigestStore()),
            provider.GetService<INotificationDigestSender>()
                ?? throw new InvalidOperationException(MissingNotificationPart.DigestSender),
            provider.GetRequiredService<INotificationUsers>(),
            provider.GetRequiredService<ILogger<NotificationDigestRunner>>(),
            provider.GetServices<INotificationReadState>()));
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
