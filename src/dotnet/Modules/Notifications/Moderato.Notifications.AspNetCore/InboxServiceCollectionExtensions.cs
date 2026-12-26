using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Localization;

namespace Moderato.Notifications.AspNetCore;

/// <summary>Registers what the inbox endpoints need.</summary>
public static class InboxApiServiceCollectionExtensions
{
    /// <summary>Adds the problem details and the texts of the inbox errors.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoNotificationInboxApi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddModeratoProblemDetails();
        services.Configure<ModeratoLocalizationOptions>(
            options => options.AddFrameworkResources(typeof(InboxApiServiceCollectionExtensions).Assembly));
        return services;
    }
}
