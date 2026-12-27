using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Localization;
using Moderato.Mail;
using Moderato.Mail.Messaging;
using Moderato.Mail.Templates;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.MailTemplates.Api;
using Moderato.Modules.MailTemplates.Application;
using Moderato.Modules.MailTemplates.Infrastructure;
using Moderato.Modules.MailTemplates.Infrastructure.Database;

namespace Moderato.Modules.MailTemplates;

/// <summary>The optional mail template module (ADR-0070): admins change the texts of the Markdown mails of the app, per
/// language and with versions, look at a preview and send a test mail to themselves. Added by the host with
/// <see cref="MailTemplatesModuleHostApplicationBuilderExtensions.AddMailTemplatesModule"/>.</summary>
public sealed class MailTemplatesModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>The module name: schema, messaging, audit and route group (<c>/api/moderato/mail-templates</c>). The
    /// mail module lists it in <c>UsedBy</c>, for the test mail.</summary>
    public const string ModuleName = MailTemplatesTables.Schema;

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;MailTemplatesModule&gt;()</c> instead of
    /// <c>AddMailTemplatesModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(MailTemplatesModuleBuilder))?.ImplementationInstance
            as MailTemplatesModuleBuilder
            ?? throw new InvalidOperationException(
                "The mail template module needs its settings: add it with builder.AddMailTemplatesModule(texts => "
                + "...).");

        services.AddModeratoMailTemplates();
        services.AddMailTemplate<TestMail>();
        services.AddDbContext<MailTemplatesDbContext>(settings.Database!);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(settings.BuildChoices());
        services.AddSingleton<EditableMails>();
        services.AddHostedService<EditableMailsCheck>();
        services.AddScoped<IMailTextStore, MailTextStore>();
        services.AddScoped<IMailTextSource, ChangedMailTexts>();
        services.AddScoped<MailTextScopes>();
        services.AddScoped<OwnMailAddress>();
        services.AddScoped<ReadMailTexts>();
        services.AddScoped<ChangeMailText>();
        services.AddScoped<TryMailText>();
        services.AddModeratoLocalization(localization => localization.AddFrameworkResources(
            typeof(MailTemplatesModule).Assembly,
            MailTemplatesErrorMessages.GetParameters));
        // The versions keep the texts themselves; the audit log tells who changed which one.
        services.AddAuditPolicy(ModuleName, AuditLevel.Full, audit => audit
            .Entity("mail-text", AuditLevel.Full, text => text
                .ExcludeValue("subject")
                .ExcludeValue("body")
                .Ignore("changedAt")
                .Ignore("changedBy")));
        services.AddMessaging(ModuleName, m => m
            .UseMail<MailTemplatesModule>()
            .UseEntityFrameworkOutbox<MailTemplatesDbContext>()
            .UseEntityFrameworkAuditing<MailTemplatesDbContext>(audit => audit
                .Entity<Domain.MailTextVersion>("mail-text", text => text.AuditId)));
        services.AddPermissions(MailTemplatesPermissions.All);
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Map<PlatformMailTextEndpoints>();
        if (MailTextScopes.HasTenants(app.ServiceProvider))
            app.Map<TenantMailTextEndpoints>();
    }
}
