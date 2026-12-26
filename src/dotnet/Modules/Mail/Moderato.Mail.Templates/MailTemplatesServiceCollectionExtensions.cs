using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Mail.Templates;

/// <summary>Chooses Markdown mails with Fluid placeholders.</summary>
public static class MailTemplatesServiceCollectionExtensions
{
    /// <summary>Writes <see cref="IMarkdownMail"/> mails from Markdown inside the master layout. Call before or after
    /// <c>AddModeratoMail</c>.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configure">Sets the colours and footer of the default layout.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddModeratoMailTemplates(
        this IServiceCollection services,
        Action<MailLayoutOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.AddOptions<MailLayoutOptions>();
        if (configure is not null)
            options.Configure(configure);

        services.TryAddSingleton<IMailLayout, DefaultMailLayout>();
        services.TryAddSingleton(provider => new MailSandbox(
            provider.GetRequiredService<MailTemplates>().Registrations.Select(r => r.Type)));
        services.TryAddSingleton(provider => new MailTemplateCatalog(provider.GetRequiredService<MailTemplates>()));
        // Scoped: a source of changed texts reads its database.
        services.TryAddScoped<MarkdownMailRenderer>();
        services.Replace(ServiceDescriptor.Scoped<IMailRenderer>(
            provider => provider.GetRequiredService<MarkdownMailRenderer>()));
        services.TryAddScoped(provider => new MailTextEditing(
            provider.GetRequiredService<MailTemplates>(),
            provider.GetRequiredService<MarkdownMailRenderer>(),
            provider.GetRequiredService<IOptions<MailOptions>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetService<IMailTenantSource>(),
            provider.GetService<ITenantLinks>()));
        return services;
    }
}
