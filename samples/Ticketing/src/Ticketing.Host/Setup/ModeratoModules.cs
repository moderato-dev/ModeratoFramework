using Moderato.AspNetCore.OpenApi;
using Moderato.Mail.Smtp;
using Moderato.Modularity;
using Moderato.Modules.Audit;
using Moderato.Modules.Identity;
using Moderato.Modules.Mail;
using Moderato.Modules.Settings;

namespace Ticketing.Host.Setup;

public static class ModeratoModules
{
    public static IHostApplicationBuilder AddModeratoModules(this IHostApplicationBuilder builder)
    {
        // The values admins give to the modules' settings while the app runs.
        builder.AddSettingsModule(settings => settings.UseSqlServerConnectionString(
            HostSettings.SettingsConnectionStringName,
            fallbackName: HostSettings.DefaultConnectionStringName));

        // The audit module records the changes of the modules, tenants and identity included.
        string[] audited = [.. builder.GetModuleRegistry().Modules.Select(module => module.Name)];
        if (audited.Length > 0)
            builder.AddAuditModule(audit => audit
                .AuditedModules(audited)
                .UseSqlServerConnectionString(
                    HostSettings.AuditConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName));

        // Invitations go by mail; in Development Mailpit catches them. After the audit: the mail module has no audit
        // records of its own.
        builder.AddMailModule(mail => mail
            .UsedBy(IdentityModule.ModuleName)
            .UseSqlServerConnectionString(
                HostSettings.MailConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName));
        builder.Services.AddModeratoMailSmtp(builder.Configuration);

        // One OpenAPI document per module and a combined one (ADR-0031), so after the last module. AddOpenApi is called
        // here, in the host project: the native XML comment generator intercepts it.
        return builder.AddModeratoOpenApiDocuments(
            (name, configure) => builder.Services.AddOpenApi(name, configure));
    }
}
