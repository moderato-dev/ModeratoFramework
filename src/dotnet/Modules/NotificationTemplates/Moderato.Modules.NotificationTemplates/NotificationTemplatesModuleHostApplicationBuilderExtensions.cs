using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.NotificationTemplates.Infrastructure;

namespace Moderato.Modules.NotificationTemplates;

/// <summary>Adds the notification template module to a host.</summary>
public static class NotificationTemplatesModuleHostApplicationBuilderExtensions
{
    /// <summary>Adds the <see cref="NotificationTemplatesModule"/>. Add it to every host with notifications, workers
    /// too:
    /// the changed texts are read when a notification is sent.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Sets the database, the languages and who may change which notification type.</param>
    /// <exception cref="InvalidOperationException">The database or the languages are missing.</exception>
    public static IHostApplicationBuilder AddNotificationTemplatesModule(
        this IHostApplicationBuilder builder,
        Action<NotificationTemplatesModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new NotificationTemplatesModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<NotificationTemplatesModule>();
    }
}
