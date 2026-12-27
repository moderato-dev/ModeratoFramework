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
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.NotificationTemplates.Api;
using Moderato.Modules.NotificationTemplates.Application;
using Moderato.Modules.NotificationTemplates.Infrastructure;
using Moderato.Modules.NotificationTemplates.Infrastructure.Database;
using Moderato.Notifications;

namespace Moderato.Modules.NotificationTemplates;

/// <summary>The optional notification template module (ADR-0070): admins change the texts of the notifications of the
/// app, per
/// channel and language and with versions, and look at a preview. Added by the host with
/// <see cref="NotificationTemplatesModuleHostApplicationBuilderExtensions.AddNotificationTemplatesModule"/>.</summary>
public sealed class NotificationTemplatesModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>The module name: schema, messaging, audit and route group (<c>/api/moderato/notification-
    /// templates</c>).</summary>
    public const string ModuleName = NotificationTemplatesTables.Schema;

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;NotificationTemplatesModule&gt;()</c>
    /// instead of <c>AddNotificationTemplatesModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(NotificationTemplatesModuleBuilder))?.ImplementationInstance
            as NotificationTemplatesModuleBuilder
            ?? throw new InvalidOperationException(
                "The notification template module needs its settings: add it with "
                + "builder.AddNotificationTemplatesModule(texts => ...).");

        services.AddDbContext<NotificationTemplatesDbContext>(settings.Database!);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(settings.BuildChoices());
        services.AddSingleton<EditableNotifications>();
        services.AddHostedService<EditableNotificationsCheck>();
        services.AddScoped<ITemplateTextStore, TemplateTextStore>();
        services.AddScoped<ChangedTemplateTexts>();
        services.AddScoped<INotificationTextSource>(provider => provider.GetRequiredService<ChangedTemplateTexts>());
        services.AddScoped<TemplateTextScopes>();
        services.AddScoped<ReadTemplateTexts>();
        services.AddScoped<ChangeTemplateText>();
        services.AddScoped<TryTemplateText>();
        services.AddModeratoLocalization(localization => localization.AddFrameworkResources(
            typeof(NotificationTemplatesModule).Assembly,
            NotificationTemplatesErrorMessages.GetParameters));
        // The versions keep the texts themselves; the audit log tells who changed which one.
        services.AddAuditPolicy(ModuleName, AuditLevel.Full, audit => audit
            .Entity("notification-text", AuditLevel.Full, text => text
                .ExcludeValue("title")
                .ExcludeValue("body")
                .Ignore("changedAt")
                .Ignore("changedBy")));
        services.AddMessaging(ModuleName, m => m
            .UseEntityFrameworkOutbox<NotificationTemplatesDbContext>()
            .UseEntityFrameworkAuditing<NotificationTemplatesDbContext>(audit => audit
                .Entity<Domain.TemplateTextVersion>("notification-text", text => text.AuditId)));
        services.AddPermissions(NotificationTemplatesPermissions.All);
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Map<PlatformTemplateTextEndpoints>();
        if (TemplateTextScopes.HasTenants(app.ServiceProvider))
            app.Map<TenantTemplateTextEndpoints>();
    }
}
