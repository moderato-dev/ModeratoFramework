using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modularity;
using Moderato.Modules.MailTemplates.Infrastructure;

namespace Moderato.Modules.MailTemplates;

/// <summary>Adds the mail template module to a host.</summary>
public static class MailTemplatesModuleHostApplicationBuilderExtensions
{
    /// <summary>Adds the <see cref="MailTemplatesModule"/>. Add it to every host with the mail module, workers too:
    /// the changed texts are read when a mail is sent.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">Sets the database, the languages and who may change which mail.</param>
    /// <returns>The builder.</returns>
    /// <exception cref="InvalidOperationException">The database or the languages are missing.</exception>
    public static IHostApplicationBuilder AddMailTemplatesModule(
        this IHostApplicationBuilder builder,
        Action<MailTemplatesModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new MailTemplatesModuleBuilder();
        configure(settings);
        settings.Validate();
        builder.Services.AddSingleton(settings);
        return builder.AddModule<MailTemplatesModule>();
    }
}
