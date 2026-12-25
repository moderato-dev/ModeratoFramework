using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Localization;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Push;

/// <summary>Registers the push channel.</summary>
public static class PushServiceCollectionExtensions
{
    /// <summary>Adds the push channel. Needs <see cref="IPushDeviceStore"/>, <c>AddModeratoNotifications</c> and
    /// <c>AddModeratoWebPush</c>.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoNotificationPush(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Configure<ModeratoLocalizationOptions>(
            localization => localization.AddFrameworkResources(typeof(PushChannel).Assembly));
        services.TryAddScoped<IPushSender, WebPushSender>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<INotificationChannel, PushChannel>());
        return services;
    }
}
