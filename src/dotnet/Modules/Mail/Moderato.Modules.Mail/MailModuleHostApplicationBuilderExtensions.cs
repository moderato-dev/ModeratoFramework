using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.Mail.Infrastructure;

namespace Moderato.Modules.Mail;

/// <summary>Adds the mail module to a host.</summary>
public static class MailModuleHostApplicationBuilderExtensions
{
    /// <summary>Adds the <see cref="MailModule"/>: the modules that queue mail and its database. The host also
    /// adds messaging, jobs, Data Protection keys and a provider.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Sets the modules and the database.</param>
    /// <returns>The builder.</returns>
    public static IHostApplicationBuilder AddMailModule(
        this IHostApplicationBuilder builder,
        Action<MailModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new MailModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<MailModule>();
    }
}
