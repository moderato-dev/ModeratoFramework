using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Inbox;

/// <summary>Registers the inbox channel.</summary>
public static class InboxServiceCollectionExtensions
{
    /// <summary>Adds the inbox channel, the user operations and the retention. Needs an
    /// <see cref="INotificationInboxStore"/>
    /// and <c>AddModeratoNotifications</c>; the summary mails then skip items read in the inbox.</summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Sets <see cref="InboxOptions"/>.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoNotificationInbox(
        this IServiceCollection services, Action<InboxOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.AddOptions<InboxOptions>().ValidateOnStart();
        if (configure is not null)
            options.Configure(configure);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<InboxOptions>, InboxOptionsValidator>());
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<INotificationChannel, InboxChannel>());
        services.TryAddScoped<InboxService>();
        services.TryAddScoped<InboxRetention>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<INotificationReadState, InboxReadState>());
        return services;
    }
}
